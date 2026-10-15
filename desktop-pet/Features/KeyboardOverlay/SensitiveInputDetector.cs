using System;
using System.Diagnostics;
using System.Windows.Automation;

namespace PennyPet
{
    internal static class SensitiveInputDetector
    {
        private static readonly KeyboardAutomationProbe Automation =
            new KeyboardAutomationProbe(InspectAutomationSensitivity);

        // Called by the MTA worker. Native password flags were already rejected
        // at capture; standard native edits need no remote accessibility calls.
        internal static bool IsSensitiveFocus(KeyboardFocusSnapshot snapshot)
        {
            if (snapshot == null || !snapshot.CanInspectInput || !snapshot.StillMatchesCurrentTarget())
                return true;
            try
            {
                using (Process process = Process.GetProcessById((int)snapshot.ProcessId))
                {
                    if (PetKeyboardPrivacyPolicy.IsCredentialProcess(process.ProcessName)) return true;
                }
            }
            catch { return true; } // The foreground process exited or cannot be identified.

            bool? sensitive = snapshot.HasNativeInputIdentity ? false : Automation.Inspect(snapshot);
            return !PetKeyboardPrivacyPolicy.CanDisplayInput(snapshot.CanInspectInput,
                snapshot.StillMatchesCurrentTarget(), sensitive, false);
        }

        private static bool? InspectAutomationSensitivity(KeyboardFocusSnapshot snapshot)
        {
            if (!snapshot.StillMatchesCurrentTarget()) return null;
            AutomationElement focused = AutomationElement.FocusedElement;
            if (focused == null || !BelongsToHost(focused, snapshot)) return null;

            // Do not require HasKeyboardFocus, runtime IDs or a ControlType.Edit:
            // custom canvases and shortcut targets need not implement those properties.
            // A document title or accessible label containing "password" is
            // not evidence that the user's current keys are password input.
            return focused.GetCurrentPropertyValue(AutomationElement.IsPasswordProperty, true) as bool?;
        }
        private static bool BelongsToHost(AutomationElement element, KeyboardFocusSnapshot snapshot)
        {
            if (element.Current.ProcessId == snapshot.ProcessId) return true;
            // Chromium may expose a renderer process through an ancestor hosted
            // by the foreground browser window. Bind it to that window explicitly.
            for (int depth = 0; element != null && depth < 16; depth++)
            {
                long handle = element.Current.NativeWindowHandle;
                if (handle != 0 && (handle == snapshot.ForegroundWindow.ToInt64() ||
                    handle == snapshot.FocusedWindow.ToInt64())) return true;
                element = TreeWalker.ControlViewWalker.GetParent(element);
            }
            return false;
        }
    }
}
