using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PennyPet.Tests
{
    [TestClass]
    public sealed class KeyboardFocusSnapshotTests
    {
        [TestMethod]
        [DataRow(30u)]
        [DataRow(31u)]
        public void SameProcessInputCanBelongToAnotherGuiThread(uint focusedThread)
        {
            Assert.AreEqual(new IntPtr(40), KeyboardFocusSnapshot.ResolveInputWindow(
                new IntPtr(10), 20, 30, true, new IntPtr(40), 20, focusedThread));
        }

        [TestMethod]
        [DataRow(21u, 31u)]
        [DataRow(0u, 31u)]
        [DataRow(20u, 0u)]
        public void ForeignOrDestroyedFocusedWindowCannotBorrowForegroundIdentity(
            uint focusedProcess, uint focusedThread)
        {
            Assert.AreEqual(IntPtr.Zero, KeyboardFocusSnapshot.ResolveInputWindow(
                new IntPtr(10), 20, 30, true, new IntPtr(40), focusedProcess, focusedThread));
        }

        [TestMethod]
        public void CanvasWithoutFocusedChildBindsShortcutsToForegroundHost()
        {
            Assert.AreEqual(new IntPtr(10), KeyboardFocusSnapshot.ResolveInputWindow(
                new IntPtr(10), 20, 30, true, IntPtr.Zero, 0, 0));
        }

        [TestMethod]
        public void FailedGuiQueryCannotBeMistakenForCanvasWithoutFocus()
        {
            Assert.AreEqual(IntPtr.Zero, KeyboardFocusSnapshot.ResolveInputWindow(
                new IntPtr(10), 20, 30, false, IntPtr.Zero, 0, 0));
        }

        [TestMethod]
        [DataRow(0, 20u, 30u)]
        [DataRow(10, 0u, 30u)]
        [DataRow(10, 20u, 0u)]
        public void MissingForegroundIdentityCannotAuthorizeShortcuts(int hwnd, uint process, uint thread)
        {
            Assert.AreEqual(IntPtr.Zero, KeyboardFocusSnapshot.ResolveInputWindow(
                new IntPtr(hwnd), process, thread, true, IntPtr.Zero, 0, 0));
        }

        [TestMethod]
        [DataRow("RichEdit")]
        [DataRow("RichEdit20WPT")]
        [DataRow("RichEditD2D")]
        [DataRow("RichEditD2DPT")]
        [DataRow("WindowsForms10.RichEditD2DPT.app.0.test")]
        public void StandardRichEditVariantsUseNativePasswordStyleChecks(string className)
        {
            Assert.IsTrue(KeyboardFocusSnapshot.IsNativeEditClass(className));
        }

        [TestMethod]
        [DataRow("RichEditD2DPTCustom")]
        [DataRow("Photoshop")]
        [DataRow("Chrome_RenderWidgetHostHWND")]
        public void CustomControlsDoNotClaimNativePasswordStyleSemantics(string className)
        {
            Assert.IsFalse(KeyboardFocusSnapshot.IsNativeEditClass(className));
        }
    }
}
