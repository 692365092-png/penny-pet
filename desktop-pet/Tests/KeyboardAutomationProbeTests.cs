using System;
using System.Collections.Concurrent;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PennyPet.Tests
{
    [TestClass]
    public sealed class KeyboardAutomationProbeTests
    {
        private static KeyboardFocusSnapshot Focus(long version = 1)
        { return new KeyboardFocusSnapshot(new IntPtr(10), 20, 30, new IntPtr(40), null, false, version, 100); }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        [DataRow(null)]
        public void AvailableProviderReturnsItsEvidence(bool? sensitive)
        {
            var probe = new KeyboardAutomationProbe(focus => sensitive, 3000);
            Assert.AreEqual(sensitive, probe.Inspect(Focus()));
        }

        [TestMethod]
        public void UnsupportedOrThrowingProviderDoesNotDisableShortcutDisplay()
        {
            var probe = new KeyboardAutomationProbe(focus => { throw new InvalidOperationException(); }, 3000);
            bool? evidence = probe.Inspect(Focus());
            Assert.IsNull(evidence);
            Assert.IsTrue(PetKeyboardPrivacyPolicy.CanDisplayInput(true, true, evidence, false));
        }

        [TestMethod]
        public void LatePasswordResultRemainsBlockedUntilFocusChanges()
        {
            int calls = 0;
            using (var entered = new ManualResetEventSlim())
            using (var release = new ManualResetEventSlim())
            {
                var probe = new KeyboardAutomationProbe(focus =>
                {
                    Interlocked.Increment(ref calls);
                    if (focus.FocusVersion != 1) return false;
                    entered.Set(); release.Wait(); return true;
                }, 20);
                try
                {
                    Assert.IsNull(probe.Inspect(Focus()));
                    Assert.IsTrue(entered.Wait(3000));
                    release.Set();
                    Assert.IsTrue(SpinWait.SpinUntil(() => probe.Inspect(Focus()) == true, 3000));
                    for (int i = 0; i < 10; i++) Assert.AreEqual(true, probe.Inspect(Focus()));
                    Assert.AreEqual(1, calls, "known password evidence must survive the next key");
                    Assert.IsTrue(SpinWait.SpinUntil(() => probe.Inspect(Focus(2)) == false, 3000));
                }
                finally { release.Set(); }
            }
        }

        [TestMethod]
        public void BlockedProviderCannotAccumulateMoreCallsOrLendResultToAnotherFocus()
        {
            int calls = 0;
            using (var entered = new ManualResetEventSlim())
            using (var release = new ManualResetEventSlim())
            {
                var probe = new KeyboardAutomationProbe(focus =>
                {
                    Interlocked.Increment(ref calls);
                    if (focus.FocusVersion == 1) { entered.Set(); release.Wait(); return true; }
                    return false;
                }, 20);
                try
                {
                    Assert.IsNull(probe.Inspect(Focus()));
                    Assert.IsTrue(entered.Wait(3000));
                    for (int i = 0; i < 1000; i++)
                        Assert.IsNull(probe.Inspect(Focus(2)));
                    Assert.AreEqual(1, Volatile.Read(ref calls));
                    release.Set();
                    Assert.IsTrue(SpinWait.SpinUntil(() => probe.Inspect(Focus(2)) == false, 3000),
                        "a recovered provider must be queried for the new target");
                }
                finally { release.Set(); }
            }
        }

        [TestMethod]
        public void BlockedAutomationStillAllowsFreshKeysThroughTheRealDeliveryWorker()
        {
            using (var entered = new ManualResetEventSlim())
            using (var release = new ManualResetEventSlim())
            using (var posted = new ManualResetEventSlim())
            {
                var probe = new KeyboardAutomationProbe(focus =>
                { entered.Set(); release.Wait(); return null; }, 20);
                var ui = new ConcurrentQueue<Action>();
                var shown = new ConcurrentQueue<string>();
                using (var worker = new KeyboardPrivacyWorker(
                    focus => PetKeyboardPrivacyPolicy.CanDisplayInput(true, true, probe.Inspect(focus), false),
                    focus => true, action => { ui.Enqueue(action); posted.Set(); },
                    key => shown.Enqueue(key.DisplayText), () => 100, 750))
                {
                    try
                    {
                        worker.SetEnabled(true);
                        worker.Offer(new KeyboardInputEventArgs(66, "B", 1, Focus()));
                        Assert.IsTrue(entered.Wait(3000));
                        Assert.IsTrue(posted.Wait(3000), "a hung UIA provider must not stop the first shortcut");
                        while (ui.TryDequeue(out Action action)) action();
                        posted.Reset();
                        worker.Offer(new KeyboardInputEventArgs(69, "E", 1, Focus(2)));
                        Assert.IsTrue(posted.Wait(3000), "switching software must also keep working");
                        while (ui.TryDequeue(out Action action)) action();
                        CollectionAssert.AreEqual(new[] { "B", "E" }, shown.ToArray());
                    }
                    finally { release.Set(); }
                }
            }
        }
    }
}
