using System;
using System.Threading.Tasks;

namespace PennyPet
{
    // UIA is optional evidence, not a prerequisite for showing a shortcut.
    // Keep at most one provider call alive, even if that provider never returns.
    internal sealed class KeyboardAutomationProbe
    {
        private readonly object _gate = new object();
        private readonly Func<KeyboardFocusSnapshot, bool?> _inspect;
        private readonly int _waitMilliseconds;
        private Task<bool?> _pending;
        private KeyboardFocusSnapshot _target;

        internal KeyboardAutomationProbe(Func<KeyboardFocusSnapshot, bool?> inspect,
            int waitMilliseconds = 100)
        {
            _inspect = inspect;
            _waitMilliseconds = waitMilliseconds;
        }

        internal bool? Inspect(KeyboardFocusSnapshot snapshot)
        {
            Task<bool?> pending;
            lock (_gate)
            {
                // A late password result still matters for subsequent keys in
                // this focus session. Never turn known sensitivity back into
                // "unknown" just because the next provider call is slow.
                if (_pending != null && _pending.IsCompleted && _pending.Result == true &&
                    KeyboardFocusSnapshot.IsSameInputTarget(_target, snapshot)) return true;
                if (_pending == null || _pending.IsCompleted)
                {
                    _target = snapshot;
                    _pending = Task.Run(() =>
                    {
                        try { return _inspect(snapshot); }
                        catch { return (bool?)null; }
                    });
                }
                else if (!KeyboardFocusSnapshot.IsSameInputTarget(_target, snapshot))
                    return null;
                pending = _pending;
            }
            return pending.Wait(_waitMilliseconds) ? pending.Result : null;
        }
    }
}
