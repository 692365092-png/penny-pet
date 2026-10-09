using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace PennyPet
{
    internal enum StickyDockLocalGestureKind
    {
        HeaderDrag,
        HorizontalResize,
        DividerResize
    }

    // Detached model projection. It carries membership/order only; live
    // geometry always comes from Sticky-owned HWND sessions.
    internal sealed class StickyDockSceneMember
    {
        internal StickyDockSceneMember(string noteId, string groupId,
            int groupOrder, bool visible, long dockVersion = 0)
        {
            if (String.IsNullOrWhiteSpace(noteId))
                throw new ArgumentException("A note id is required.",
                    nameof(noteId));
            NoteId = noteId.Trim();
            GroupId = (groupId ?? String.Empty).Trim();
            GroupOrder = groupOrder;
            Visible = visible;
            DockVersion = dockVersion;
        }

        internal string NoteId { get; private set; }
        internal string GroupId { get; private set; }
        internal int GroupOrder { get; private set; }
        internal bool Visible { get; private set; }
        internal long DockVersion { get; private set; }
    }

    internal sealed class StickyDockSceneProjection
    {
        private readonly StickyDockSceneMember[] _members;
        private readonly Dictionary<string, StickyDockSceneMember> _byId;

        internal StickyDockSceneProjection(
            IEnumerable<StickyDockSceneMember> members, long revision)
        {
            _members = members == null
                ? new StickyDockSceneMember[0]
                : new List<StickyDockSceneMember>(members).ToArray();
            _byId = new Dictionary<string, StickyDockSceneMember>(
                StringComparer.OrdinalIgnoreCase);
            foreach (StickyDockSceneMember member in _members)
            {
                if (member == null || _byId.ContainsKey(member.NoteId))
                    throw new ArgumentException(
                        "Dock scene members must be non-null and unique.",
                        nameof(members));
                _byId.Add(member.NoteId, member);
            }
            Members = Array.AsReadOnly(_members);
            Revision = revision;
        }

        internal IReadOnlyList<StickyDockSceneMember> Members
            { get; private set; }
        internal long Revision { get; private set; }

        internal IReadOnlyList<string> VisibleGroup(string noteId)
        {
            StickyDockSceneMember source;
            if (String.IsNullOrWhiteSpace(noteId) ||
                !_byId.TryGetValue(noteId, out source) ||
                !source.Visible)
                return Array.AsReadOnly(new string[0]);

            if (String.IsNullOrEmpty(source.GroupId))
                return Array.AsReadOnly(new[] { source.NoteId });

            List<StickyDockSceneMember> group =
                new List<StickyDockSceneMember>();
            foreach (StickyDockSceneMember member in _members)
                if (member.Visible &&
                    String.Equals(member.GroupId, source.GroupId,
                        StringComparison.OrdinalIgnoreCase))
                    group.Add(member);
            group.Sort(delegate(StickyDockSceneMember left,
                StickyDockSceneMember right)
            {
                int order = left.GroupOrder.CompareTo(right.GroupOrder);
                return order != 0 ? order :
                    StringComparer.OrdinalIgnoreCase.Compare(
                        left.NoteId, right.NoteId);
            });
            List<string> ids = new List<string>(group.Count);
            foreach (StickyDockSceneMember member in group)
                ids.Add(member.NoteId);
            return ids.AsReadOnly();
        }

        internal IReadOnlyList<string> VisibleNoteIds()
        {
            List<string> ids = new List<string>();
            foreach (StickyDockSceneMember member in _members)
                if (member.Visible) ids.Add(member.NoteId);
            return ids.AsReadOnly();
        }

        internal long VersionOf(string noteId)
        {
            StickyDockSceneMember member;
            return !String.IsNullOrWhiteSpace(noteId) &&
                _byId.TryGetValue(noteId, out member)
                ? member.DockVersion : Int64.MinValue;
        }

        internal IReadOnlyList<string> AffectedIds(
            string sourceNoteId, string targetNoteId)
        {
            List<string> ids = new List<string>();
            HashSet<string> seen = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            foreach (string id in VisibleGroup(sourceNoteId))
                if (seen.Add(id)) ids.Add(id);
            if (!String.IsNullOrWhiteSpace(targetNoteId))
                foreach (string id in VisibleGroup(targetNoteId))
                    if (seen.Add(id)) ids.Add(id);
            return ids.AsReadOnly();
        }

        internal StickyDockSceneProjection ApplyProvisional(
            StickyDockLocalGestureCompletion completion)
        {
            if (completion == null ||
                (completion.Intent != StickyDockCommitIntent.Detach &&
                 completion.Intent != StickyDockCommitIntent.MergeAfter))
                return this;

            Dictionary<string, StickyDockSceneMember> next =
                new Dictionary<string, StickyDockSceneMember>(
                    StringComparer.OrdinalIgnoreCase);
            foreach (StickyDockSceneMember member in _members)
                next[member.NoteId] = member;

            IReadOnlyList<string> sourceGroup =
                VisibleGroup(completion.SourceNoteId);
            if (completion.Intent == StickyDockCommitIntent.Detach)
            {
                StickyDockSceneMember source;
                if (!next.TryGetValue(completion.SourceNoteId,
                    out source)) return this;
                next[source.NoteId] = new StickyDockSceneMember(
                    source.NoteId, String.Empty, -1,
                    source.Visible, source.DockVersion);
                int order = 0;
                foreach (string id in sourceGroup)
                {
                    if (String.Equals(id, source.NoteId,
                        StringComparison.OrdinalIgnoreCase))
                        continue;
                    StickyDockSceneMember member = next[id];
                    next[id] = new StickyDockSceneMember(
                        member.NoteId, member.GroupId, order++,
                        member.Visible, member.DockVersion);
                }
            }
            else
            {
                IReadOnlyList<string> targetGroup =
                    VisibleGroup(completion.TargetNoteId);
                if (targetGroup.Count == 0) return this;
                List<string> merged = new List<string>();
                foreach (string id in targetGroup)
                {
                    merged.Add(id);
                    if (String.Equals(id,
                        completion.TargetNoteId,
                        StringComparison.OrdinalIgnoreCase))
                        foreach (string sourceId in sourceGroup)
                            merged.Add(sourceId);
                }
                string groupId = next[completion.TargetNoteId].GroupId;
                if (String.IsNullOrEmpty(groupId))
                    groupId = "pending:" +
                        completion.GestureId.ToString(
                            System.Globalization.CultureInfo.InvariantCulture);
                for (int index = 0; index < merged.Count; index++)
                {
                    StickyDockSceneMember member = next[merged[index]];
                    next[member.NoteId] =
                        new StickyDockSceneMember(
                            member.NoteId, groupId, index,
                            member.Visible, member.DockVersion);
                }
            }
            return new StickyDockSceneProjection(
                next.Values, Revision);
        }
    }

    // R22 candidate runtime. It is deliberately model/repository agnostic:
    // no Pet callback, save, dispatcher or mailbox is available here.
    // R23 will attach its completion object to the commit/ack protocol.
    internal sealed class StickyDockLocalGestureRuntime
    {
        // The pointer is released in physical pixels, while WPF reports the
        // drag in DIP. A 20px physical window made a normal mouse release
        // miss at 150%/200% scaling, so keep a DPI-independent, human-sized
        // magnetic band for the local gesture and leave the pure core rule
        // unchanged for callers that need exact geometry.
        private const int HeaderSnapThresholdPhysicalPixels = 48;
        private readonly Func<string, WindowFacts> _captureFacts;
        private readonly Func<IReadOnlyList<DockWindowTarget>, string, bool>
            _applyFollowers;
        private StickyDockSceneProjection _scene;
        private DisplayTopologySnapshot _topology;
        private LocalGesture _active;
        private long _nextGestureId;
        private long _nextPlanSequence;

        internal StickyDockLocalGestureRuntime(
            Func<string, WindowFacts> captureFacts,
            Func<IReadOnlyList<DockWindowTarget>, string, bool> applyFollowers)
        {
            _captureFacts = captureFacts ??
                throw new ArgumentNullException(nameof(captureFacts));
            _applyFollowers = applyFollowers ??
                throw new ArgumentNullException(nameof(applyFollowers));
        }

        internal bool IsActive { get { return _active != null; } }
        internal string LastSnapTargetNoteId { get; private set; }
        internal string SplitGuideParentNoteId
        {
            get
            {
                LocalGesture gesture = _active;
                return gesture != null &&
                    gesture.Kind == StickyDockLocalGestureKind.HeaderDrag &&
                    gesture.SplitEligible
                    ? gesture.MemberIds[gesture.SourceIndex - 1]
                    : String.Empty;
            }
        }

        internal void SetScene(StickyDockSceneProjection scene)
        {
            _scene = scene;
        }

        internal StickyDockSceneProjection ApplyProvisional(
            StickyDockLocalGestureCompletion completion)
        {
            if (_scene == null || completion == null)
                return _scene;
            _scene = _scene.ApplyProvisional(completion);
            return _scene;
        }

        internal void SetTopology(DisplayTopologySnapshot topology)
        {
            _topology = topology;
        }

        internal bool AffectsStructure(IEnumerable<string> noteIds)
        {
            LocalGesture gesture = _active;
            if (gesture == null) return false;
            if (noteIds == null) return true;

            HashSet<string> affected = new HashSet<string>(
                noteIds, StringComparer.OrdinalIgnoreCase);
            if (affected.Count == 0) return true;
            foreach (string id in gesture.MemberIds)
                if (affected.Contains(id)) return true;

            if (!String.IsNullOrEmpty(LastSnapTargetNoteId) &&
                _scene != null)
                foreach (string id in
                    _scene.VisibleGroup(LastSnapTargetNoteId))
                    if (affected.Contains(id)) return true;
            return false;
        }

        internal IReadOnlyList<DockWindowTarget>
            CancelAndRestore()
        {
            LocalGesture gesture = _active;
            _active = null;
            LastSnapTargetNoteId = String.Empty;
            return gesture == null
                ? Array.AsReadOnly(new DockWindowTarget[0])
                : gesture.BaselineTargets();
        }

        // A display generation change does not make the pointer gesture a
        // Pet-side operation again. Re-capture the current component on the
        // new topology and continue locally when every HWND is still valid.
        // If the source/session/relation disappeared, the caller ends the
        // gesture and lets the low-frequency topology reconcile rebuild it.
        internal bool TryRebaseTopology(
            DisplayTopologySnapshot topology)
        {
            if (topology == null) return false;
            LocalGesture previous = _active;
            _topology = topology;
            if (previous == null) return true;
            if (previous.Detached || _scene == null)
                return false;

            IReadOnlyList<string> ids =
                _scene.VisibleGroup(previous.SourceNoteId);
            if (ids.Count == 0 ||
                (previous.Kind !=
                    StickyDockLocalGestureKind.HeaderDrag &&
                 ids.Count < 2))
                return false;

            List<WindowFacts> facts =
                new List<WindowFacts>(ids.Count);
            int sourceIndex = -1;
            for (int index = 0; index < ids.Count; index++)
            {
                WindowFacts current = _captureFacts(ids[index]);
                if (current == null ||
                    current.TopologyGeneration !=
                        topology.Generation ||
                    !current.PhysicalBounds.IsValid)
                    return false;
                if (String.Equals(current.WindowId,
                    previous.SourceNoteId,
                    StringComparison.OrdinalIgnoreCase))
                    sourceIndex = index;
                facts.Add(current);
            }
            if (sourceIndex < 0 ||
                (previous.Kind ==
                    StickyDockLocalGestureKind.DividerResize &&
                 sourceIndex == facts.Count - 1))
                return false;

            _active = new LocalGesture(
                previous.GestureId, previous.Kind,
                sourceIndex, facts.ToArray(),
                _scene.Revision, topology.Generation);
            _active.SetSnapCandidates(previous.Kind ==
                StickyDockLocalGestureKind.HeaderDrag
                ? CaptureSnapCandidates(_active.ActiveMemberIds)
                : null);
            LastSnapTargetNoteId = String.Empty;
            return true;
        }

        internal long TryBegin(StickyDockLocalGestureKind kind,
            string sourceNoteId)
        {
            if (_active != null || _scene == null || _topology == null)
                return 0;
            IReadOnlyList<string> ids =
                _scene.VisibleGroup(sourceNoteId);
            if (ids.Count == 0 ||
                (kind != StickyDockLocalGestureKind.HeaderDrag &&
                    ids.Count < 2))
                return 0;

            List<WindowFacts> facts = new List<WindowFacts>(ids.Count);
            int sourceIndex = -1;
            for (int index = 0; index < ids.Count; index++)
            {
                WindowFacts current = _captureFacts(ids[index]);
                if (current == null ||
                    current.TopologyGeneration != _topology.Generation ||
                    !current.PhysicalBounds.IsValid)
                    return 0;
                if (String.Equals(current.WindowId, sourceNoteId,
                    StringComparison.OrdinalIgnoreCase))
                    sourceIndex = index;
                facts.Add(current);
            }
            if (sourceIndex < 0 ||
                (kind == StickyDockLocalGestureKind.DividerResize &&
                    sourceIndex == facts.Count - 1))
                return 0;

            long gestureId = ++_nextGestureId;
            if (gestureId <= 0)
                gestureId = _nextGestureId = 1;
            _active = new LocalGesture(gestureId, kind,
                sourceIndex, facts.ToArray(), _scene.Revision,
                _topology.Generation);
            _active.SetSnapCandidates(kind ==
                StickyDockLocalGestureKind.HeaderDrag
                ? CaptureSnapCandidates(_active.ActiveMemberIds)
                : null);
            LastSnapTargetNoteId = String.Empty;
            return gestureId;
        }

        // Only the active gesture members move while the pointer is down.
        // Snapshot the other visible windows once so every mouse move stays
        // inside the geometry layer instead of querying every HWND again.
        private IReadOnlyList<DockWindowTarget> CaptureSnapCandidates(
            IReadOnlyList<string> activeMemberIds)
        {
            if (_scene == null || _topology == null)
                return Array.AsReadOnly(new DockWindowTarget[0]);

            HashSet<string> active = new HashSet<string>(
                activeMemberIds ?? new string[0],
                StringComparer.OrdinalIgnoreCase);
            List<DockWindowTarget> candidates =
                new List<DockWindowTarget>();
            foreach (string noteId in _scene.VisibleNoteIds())
            {
                if (active.Contains(noteId)) continue;
                WindowFacts facts = _captureFacts(noteId);
                if (facts == null ||
                    facts.TopologyGeneration != _topology.Generation ||
                    !facts.PhysicalBounds.IsValid)
                    continue;
                candidates.Add(new DockWindowTarget(
                    noteId, facts.PhysicalBounds));
            }
            return candidates.AsReadOnly();
        }

        internal bool MoveHeader(WindowFacts sourceFacts)
        {
            LocalGesture gesture = _active;
            if (gesture == null ||
                gesture.Kind != StickyDockLocalGestureKind.HeaderDrag ||
                !gesture.MatchesSource(sourceFacts, _topology))
                return false;

            bool wasDetached = gesture.Detached;
            gesture.EvaluateSplit(sourceFacts, DateTime.UtcNow);
            if (gesture.Detached)
            {
                if (!wasDetached && !ApplyFollowers(
                        gesture.BaselineTargets(), gesture.SourceNoteId))
                    return false;
                // A hold-to-detach gesture finishes the split first. Do not
                // visually reattach to a parent while committing Detach.
                LastSnapTargetNoteId = String.Empty;
                return true;
            }

            DockGroupLogicalState group;
            if (!StickyPlacementRules.TryBuildLiveDockState(
                gesture.Baseline, sourceFacts, _topology, out group))
                return false;

            DisplaySurfaceSnapshot surface =
                _topology.FindByRuntimeGdiName(
                    sourceFacts.RuntimeGdiName) ??
                _topology.FindByTargetKey(sourceFacts.ActiveTargetKey);
            if (surface == null) return false;

            DockPlacementPlan plan;
            try
            {
                plan = DockPlacementPlanner.Plan(group, sourceFacts,
                    surface, sourceFacts.Dpi,
                    sourceFacts.TopologyGeneration,
                    ++_nextPlanSequence);
            }
            catch (ArgumentException)
            {
                return false;
            }
            bool applied = ApplyFollowers(plan.WindowTargets,
                gesture.SourceNoteId);
            LastSnapTargetNoteId = applied
                ? FindSnapTarget(sourceFacts, gesture)
                : String.Empty;
            return applied;
        }

        private string FindSnapTarget(WindowFacts sourceFacts,
            LocalGesture gesture)
        {
            // The native source is the window under the pointer. Its actual
            // edge is the only reliable release coordinate: a child can be
            // dragged onto a target while the group's root remains hundreds
            // of pixels away until the final reflow.
            return StickyDockOperations.FindSnapTarget(
                new DockWindowTarget(sourceFacts.WindowId,
                    sourceFacts.PhysicalBounds),
                gesture.SnapCandidates,
                HeaderSnapThresholdPhysicalPixels) ?? String.Empty;
        }

        internal IReadOnlyList<DockWindowTarget>
            BuildHeaderSnapTargets()
        {
            LocalGesture gesture = _active;
            if (gesture == null ||
                gesture.Kind !=
                    StickyDockLocalGestureKind.HeaderDrag ||
                String.IsNullOrEmpty(
                    LastSnapTargetNoteId))
                return Array.AsReadOnly(
                    new DockWindowTarget[0]);

            WindowFacts target =
                _captureFacts(LastSnapTargetNoteId);
            WindowFacts source =
                _captureFacts(gesture.SourceNoteId);
            if (target == null || source == null ||
                target.TopologyGeneration !=
                    source.TopologyGeneration)
                return Array.AsReadOnly(
                    new DockWindowTarget[0]);

            PhysicalRect targetRect =
                target.PhysicalBounds;
            // Reflow the insertion and the target's remaining tail together.
            // Translating only the incoming group leaves existing children
            // overlapping and causes the next group drag to jump positions.
            var order = new List<string>(gesture.ActiveMemberIds);
            bool afterParent = false;
            foreach (string id in _scene.VisibleGroup(target.WindowId))
            {
                if (afterParent) order.Add(id);
                if (String.Equals(id, target.WindowId,
                    StringComparison.OrdinalIgnoreCase)) afterParent = true;
            }
            long top = targetRect.Bottom;
            List<DockWindowTarget> targets =
                new List<DockWindowTarget>();
            foreach (string noteId in order)
            {
                WindowFacts facts =
                    _captureFacts(noteId);
                if (facts == null ||
                    !facts.PhysicalBounds.IsValid || facts.Dpi <= 0 ||
                    facts.TopologyGeneration != target.TopologyGeneration)
                    return Array.AsReadOnly(
                        new DockWindowTarget[0]);
                PhysicalRect rect =
                    facts.PhysicalBounds;
                int height = checked((int)Math.Round(
                    rect.Height * (double)target.Dpi / facts.Dpi,
                    MidpointRounding.AwayFromZero));
                if (top < Int32.MinValue || top + height > Int32.MaxValue)
                    return Array.AsReadOnly(
                        new DockWindowTarget[0]);
                targets.Add(new DockWindowTarget(
                    noteId, new PhysicalRect(
                        targetRect.Left, (int)top,
                        targetRect.Width, height)));
                top += height;
            }
            return targets.AsReadOnly();
        }

        internal bool ResizeHorizontal(int proposedLeft,
            int proposedWidth)
        {
            LocalGesture gesture = _active;
            if (gesture == null ||
                gesture.Kind !=
                    StickyDockLocalGestureKind.HorizontalResize ||
                proposedWidth <= 0)
                return false;
            List<DockRect> layout =
                StickyDockGeometry.CalculateHorizontalResizeTargets(
                    gesture.StartBounds, gesture.SourceIndex,
                    proposedLeft, proposedWidth);
            return ApplyFollowers(
                gesture.TargetsFromLayout(layout, false),
                gesture.SourceNoteId);
        }

        internal bool ResizeDivider(int proposedSourceHeight)
        {
            LocalGesture gesture = _active;
            if (gesture == null ||
                gesture.Kind != StickyDockLocalGestureKind.DividerResize ||
                proposedSourceHeight <= 0)
                return false;
            List<DockRect> layout =
                StickyDockGeometry
                    .CalculateDockMemberResizeTargetsExact(
                        gesture.StartBounds, gesture.SourceIndex,
                        proposedSourceHeight);
            return ApplyFollowers(
                gesture.TargetsFromLayout(layout, true),
                gesture.SourceNoteId);
        }

        internal StickyDockLocalGestureCompletion Complete()
        {
            LocalGesture gesture = _active;
            _active = null;
            if (gesture == null)
            {
                LastSnapTargetNoteId = String.Empty;
                return null;
            }

            string target = gesture.Kind ==
                    StickyDockLocalGestureKind.HeaderDrag
                ? LastSnapTargetNoteId : String.Empty;
            StickyDockCommitIntent intent =
                gesture.Kind ==
                    StickyDockLocalGestureKind.HorizontalResize
                    ? StickyDockCommitIntent.HorizontalResize
                : gesture.Kind ==
                    StickyDockLocalGestureKind.DividerResize
                    ? StickyDockCommitIntent.DividerResize
                : gesture.Detached
                    ? StickyDockCommitIntent.Detach
                : !String.IsNullOrEmpty(target)
                    ? StickyDockCommitIntent.MergeAfter
                    : StickyDockCommitIntent.Move;

            IReadOnlyList<string> affected =
                _scene.AffectedIds(
                    gesture.SourceNoteId, target);
            Dictionary<string, long> versions =
                new Dictionary<string, long>(
                    StringComparer.OrdinalIgnoreCase);
            foreach (string id in affected)
                versions[id] = _scene.VersionOf(id);

            LastSnapTargetNoteId = String.Empty;
            return new StickyDockLocalGestureCompletion(
                gesture.GestureId, gesture.Kind,
                intent, gesture.SourceNoteId, target,
                gesture.SceneRevision,
                gesture.TopologyGeneration,
                gesture.MemberIds, affected, versions, gesture.BaselineTargets());
        }

        internal void Cancel()
        {
            _active = null;
            LastSnapTargetNoteId = String.Empty;
        }

        private bool ApplyFollowers(
            IReadOnlyList<DockWindowTarget> targets,
            string sourceNoteId)
        {
            if (targets == null) return false;
            List<DockWindowTarget> followers =
                new List<DockWindowTarget>(targets.Count);
            foreach (DockWindowTarget target in targets)
                if (target != null &&
                    !String.Equals(target.NoteId, sourceNoteId,
                        StringComparison.OrdinalIgnoreCase))
                    followers.Add(target);
            return _applyFollowers(
                followers.AsReadOnly(), sourceNoteId);
        }

        private sealed class LocalGesture
        {
            internal LocalGesture(long gestureId,
                StickyDockLocalGestureKind kind, int sourceIndex,
                WindowFacts[] baseline, long sceneRevision,
                long topologyGeneration)
            {
                GestureId = gestureId;
                Kind = kind;
                SourceIndex = sourceIndex;
                Baseline = baseline;
                SceneRevision = sceneRevision;
                TopologyGeneration = topologyGeneration;
                SourceNoteId = baseline[sourceIndex].WindowId;
                StartBounds = new DockRect[baseline.Length];
                string[] ids = new string[baseline.Length];
                for (int index = 0; index < baseline.Length; index++)
                {
                    WindowFacts facts = baseline[index];
                    PhysicalRect rect = facts.PhysicalBounds;
                    StartBounds[index] = new DockRect(
                        rect.Left, rect.Top, rect.Width, rect.Height);
                    ids[index] = facts.WindowId;
                }
                MemberIds = Array.AsReadOnly(ids);
                StartedUtc = DateTime.UtcNow;
                SplitEligible = kind ==
                    StickyDockLocalGestureKind.HeaderDrag &&
                    sourceIndex > 0;
            }

            internal long GestureId { get; private set; }
            internal StickyDockLocalGestureKind Kind { get; private set; }
            internal int SourceIndex { get; private set; }
            internal WindowFacts[] Baseline { get; private set; }
            internal DockRect[] StartBounds { get; private set; }
            internal string SourceNoteId { get; private set; }
            internal long SceneRevision { get; private set; }
            internal long TopologyGeneration { get; private set; }
            internal IReadOnlyList<string> MemberIds { get; private set; }
            internal DateTime StartedUtc { get; private set; }
            internal bool SplitEligible { get; private set; }
            internal bool Detached { get; private set; }
            internal IReadOnlyList<DockWindowTarget> SnapCandidates
                { get; private set; }
            internal IReadOnlyList<string> ActiveMemberIds
            {
                get
                {
                    return Detached
                        ? Array.AsReadOnly(new[] { SourceNoteId })
                        : MemberIds;
                }
            }

            internal void SetSnapCandidates(
                IReadOnlyList<DockWindowTarget> candidates)
            {
                SnapCandidates = candidates ??
                    Array.AsReadOnly(new DockWindowTarget[0]);
            }

            internal void EvaluateSplit(WindowFacts facts,
                DateTime nowUtc)
            {
                if (!SplitEligible || Detached ||
                    facts == null) return;
                PhysicalRect start =
                    Baseline[SourceIndex].PhysicalBounds;
                PhysicalRect current = facts.PhysicalBounds;
                double held =
                    (nowUtc - StartedUtc).TotalMilliseconds;
                if (StickyDockOperations.CancelsDockSplitHold(
                    held, current.Left - start.Left,
                    current.Top - start.Top))
                {
                    SplitEligible = false;
                    return;
                }
                if (held >=
                    StickyDockOperations.SplitHoldMilliseconds)
                {
                    Detached = true;
                    SplitEligible = false;
                }
            }

            internal bool MatchesSource(WindowFacts facts,
                DisplayTopologySnapshot topology)
            {
                return facts != null && topology != null &&
                    facts.TopologyGeneration == TopologyGeneration &&
                    topology.Generation == TopologyGeneration &&
                    String.Equals(facts.WindowId, SourceNoteId,
                        StringComparison.OrdinalIgnoreCase);
            }

            internal IReadOnlyList<DockWindowTarget> BaselineTargets()
            {
                List<DockWindowTarget> targets =
                    new List<DockWindowTarget>(
                        Baseline.Length);
                foreach (WindowFacts facts in Baseline)
                    targets.Add(new DockWindowTarget(
                        facts.WindowId,
                        facts.PhysicalBounds));
                return targets.AsReadOnly();
            }

            internal IReadOnlyList<DockWindowTarget> TargetsFromLayout(
                IList<DockRect> layout, bool tailOnly)
            {
                List<DockWindowTarget> targets =
                    new List<DockWindowTarget>();
                for (int index = 0; index < layout.Count; index++)
                {
                    int memberIndex = tailOnly
                        ? SourceIndex + index + 1
                        : (index < SourceIndex
                            ? index : index + 1);
                    DockRect rect = layout[index];
                    targets.Add(new DockWindowTarget(
                        Baseline[memberIndex].WindowId,
                        new PhysicalRect(rect.Left, rect.Top,
                            rect.Width, rect.Height)));
                }
                return targets.AsReadOnly();
            }
        }
    }

    internal sealed class StickyDockLocalGestureCompletion
    {
        internal StickyDockLocalGestureCompletion(long gestureId,
            StickyDockLocalGestureKind kind,
            StickyDockCommitIntent intent,
            string sourceNoteId, string targetNoteId,
            long sceneRevision, long topologyGeneration,
            IReadOnlyList<string> memberIds,
            IReadOnlyList<string> affectedMemberIds,
            IDictionary<string, long> baselineVersions,
            IReadOnlyList<DockWindowTarget> rollbackTargets = null)
        {
            RollbackTargets = rollbackTargets ?? Array.AsReadOnly(new DockWindowTarget[0]);
            GestureId = gestureId;
            Kind = kind;
            Intent = intent;
            SourceNoteId = sourceNoteId ?? String.Empty;
            TargetNoteId = targetNoteId ?? String.Empty;
            SceneRevision = sceneRevision;
            TopologyGeneration = topologyGeneration;
            MemberIds = memberIds ??
                Array.AsReadOnly(new string[0]);
            AffectedMemberIds = affectedMemberIds ??
                Array.AsReadOnly(new string[0]);
            BaselineVersions =
                new ReadOnlyDictionary<string, long>(
                    baselineVersions == null
                        ? new Dictionary<string, long>(
                            StringComparer.OrdinalIgnoreCase)
                        : new Dictionary<string, long>(
                            baselineVersions,
                            StringComparer.OrdinalIgnoreCase));
        }

        internal IReadOnlyList<DockWindowTarget> RollbackTargets { get; private set; }
        internal long GestureId { get; private set; }
        internal StickyDockLocalGestureKind Kind { get; private set; }
        internal StickyDockCommitIntent Intent { get; private set; }
        internal string SourceNoteId { get; private set; }
        internal string TargetNoteId { get; private set; }
        internal long SceneRevision { get; private set; }
        internal long TopologyGeneration { get; private set; }
        internal IReadOnlyList<string> MemberIds { get; private set; }
        internal IReadOnlyList<string> AffectedMemberIds
            { get; private set; }
        internal IReadOnlyDictionary<string, long> BaselineVersions
            { get; private set; }
    }
}
