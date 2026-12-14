using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;

namespace PennyPet
{
    // Coordinates keyboard hook events, privacy scans and overlay delivery.
    internal sealed partial class PetForm
    {
        private static readonly uint OwnKeyboardProcessId =
            (uint)Process.GetCurrentProcess().Id;

        private void KeyboardActivity(object sender, KeyboardInputEventArgs e)
        {
            // Modal input can include a separate Windows IME candidate window.
            if (IsDisposed || !IsHandleCreated || _exiting ||
                _windowLayers.HasActiveModal) return;
            // Offer at the event boundary, before any Pet UI queue delay.
            _keyboardPrivacy.Offer(e);
            bool shouldQueue;
            lock (_keyboardQueueGate)
            {
                _latestKeyboardEvent = e;
                shouldQueue = !_keyboardUiDispatchQueued;
                if (shouldQueue) _keyboardUiDispatchQueued = true;
            }
            if (!shouldQueue) return;
            try
            {
                BeginInvoke((MethodInvoker)ProcessPendingKeyboardActivity);
            }
            catch
            {
                lock (_keyboardQueueGate) _keyboardUiDispatchQueued = false;
            }
        }

        private void ProcessPendingKeyboardActivity()
        {
            KeyboardInputEventArgs keyboardEvent;
            lock (_keyboardQueueGate)
            {
                keyboardEvent = _latestKeyboardEvent;
                _latestKeyboardEvent = null;
                _keyboardUiDispatchQueued = false;
            }
            if (keyboardEvent == null || _interaction.PointerDown || _exiting) return;
            if (ShouldSuppressKeyboardFeedback(
                keyboardEvent.FocusSnapshot))
            {
                _keyOverlay.HideImmediately();
                return;
            }
            if (keyboardEvent.FocusSnapshot == null || !keyboardEvent.FocusSnapshot.CanInspectInput)
                _keyOverlay.HideImmediately();
            TriggerTypingAnimation();
        }

        private void KeyboardFocusChanged(object sender, EventArgs e)
        {
            _keyboardPrivacy.Invalidate();
            if (!IsDisposed && !_keyOverlay.IsDisposed) _keyOverlay.HideImmediately();
        }

        private void PublishCheckedKeyboardInput(KeyboardInputEventArgs input)
        {
            if (IsDisposed || _interaction.PointerDown || _exiting || !_settings.ShowKeyOverlay ||
                ShouldSuppressKeyboardFeedback(input.FocusSnapshot))
            {
                _keyOverlay.HideImmediately();
                return;
            }
            _keyOverlay.ShowKeyRepeatCount(this, input.DisplayText, input.RepeatCount, input.VirtualKeyCode);
        }

        private bool ShouldSuppressKeyboardFeedback(
            KeyboardFocusSnapshot focusSnapshot)
        {
            if (_windowLayers.HasActiveModal) return true;
            bool ownApplicationInput = focusSnapshot != null &&
                focusSnapshot.ProcessId == OwnKeyboardProcessId;
            return PetKeyboardPrivacyPolicy.ShouldSuppressOwnApplicationInput(
                ownApplicationInput, HasFocusedOwnNoteTextInput());
        }

        private void PetWindowLayerChanged(object sender, EventArgs e)
        {
            if (_windowLayers.HasActiveModal)
            {
                _keyboardPrivacy.Invalidate();
                _keyOverlay.HideImmediately();
            }
            else _keyOverlay.UpdatePosition(this);
            if (_stickyWorkspace != null)
                _stickyWorkspace.ApplyWindowLayer();
            _bubbleCoordinator.ApplyWindowLayer();
        }



    }
}
