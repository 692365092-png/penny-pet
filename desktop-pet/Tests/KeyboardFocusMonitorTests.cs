using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PennyPet.Tests
{
    [TestClass]
    public sealed class KeyboardFocusMonitorTests
    {
        private static KeyboardFocusSnapshot Focus(bool native = false, bool password = false)
        {
            return new KeyboardFocusSnapshot(new IntPtr(10), 20, 30, new IntPtr(40),
                null, native, KeyboardFocusMonitor.Version, 100, nativePassword: password);
        }

        private sealed class Scene : IDisposable
        {
            internal KeyboardFocusSnapshot Current = Focus();
            internal readonly KeyboardFocusMonitor Monitor;
            internal int Changes;
            internal Scene()
            {
                Monitor = new KeyboardFocusMonitor(() => Changes++,
                    id => new IntPtr(id), hook => { }, () => Current);
                Assert.IsTrue(Monitor.Start());
            }
            internal void Send(uint type, int hwnd = 40, int objectId = -4, int childId = 101)
            { Monitor.HandleEvent(type, new IntPtr(hwnd), objectId, childId); }
            public void Dispose() { Monitor.Dispose(); }
        }

        [TestMethod]
        public void BackgroundFocusDoesNotCancelForegroundInput()
        {
            using (var s = new Scene())
            {
                s.Send(0x8005);
                long version = KeyboardFocusMonitor.Version;
                s.Send(0x8005, hwnd: 99);
                Assert.AreEqual(1, s.Changes);
                Assert.AreEqual(version, KeyboardFocusMonitor.Version);
                s.Send(0x800A);
                Assert.AreEqual(1, s.Changes);
            }
        }

        [TestMethod]
        [DataRow(10)]
        [DataRow(40)]
        public void OrdinaryControlStateDoesNotCancelInputEvenOnFocusedCanvas(int eventWindow)
        {
            using (var s = new Scene())
            {
                s.Send(0x8005, hwnd: eventWindow);
                long version = KeyboardFocusMonitor.Version;
                s.Send(0x800A, hwnd: eventWindow, childId: 102);
                s.Send(0x800A, hwnd: eventWindow, objectId: -8); // Caret, not the input.
                s.Send(0x800A, hwnd: 99);
                Assert.AreEqual(1, s.Changes);
                Assert.AreEqual(version, KeyboardFocusMonitor.Version);
                s.Send(0x800A, hwnd: eventWindow);
                Assert.AreEqual(1, s.Changes, "tool or selection changes must not discard the shortcut that caused them");
                Assert.AreEqual(version, KeyboardFocusMonitor.Version);
            }
        }

        [TestMethod]
        public void SameHostVirtualFocusTransitionsAlwaysRevokeOutput()
        {
            using (var s = new Scene())
            {
                s.Send(0x8005);
                s.Send(0x8005, childId: 102);
                s.Send(0x8005);
                s.Send(0x8005); // A provider may reuse an ID after leaving and returning.
                Assert.AreEqual(4, s.Changes);
            }
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(-4)]
        public void NativePasswordStyleChangeStillRevokesOutput(int stateObject)
        {
            using (var s = new Scene())
            {
                s.Current = Focus(native: true);
                s.Send(0x8005, childId: 0);
                s.Current = Focus(password: true);
                s.Send(0x800A, objectId: stateObject, childId: 0);
                Assert.AreEqual(2, s.Changes);
            }
        }

        [TestMethod]
        public void CanvasStateEventsWithoutAPreviousFocusEventDoNotCancelInput()
        {
            using (var s = new Scene())
            {
                s.Send(0x800A, hwnd: 99);
                Assert.AreEqual(0, s.Changes);
                s.Send(0x800A);
                Assert.AreEqual(0, s.Changes);
            }
        }

        [TestMethod]
        public void ForegroundLeaveAndReturnRevokesButFollowingStateEventsDoNot()
        {
            using (var s = new Scene())
            {
                s.Send(0x8005);
                s.Send(3, hwnd: 99);
                s.Send(3, hwnd: 10);
                Assert.AreEqual(3, s.Changes);
                s.Send(0x800A, childId: 102);
                Assert.AreEqual(3, s.Changes);
            }
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(1)]
        [DataRow(2)]
        public void PartialHookFailureIsUnavailableCleansUpAndCanRetry(int failAt)
        {
            int registrations = 0;
            var released = new List<IntPtr>();
            bool fail = true;
            using (var monitor = new KeyboardFocusMonitor(() => { }, eventId =>
            {
                int index = registrations++;
                return fail && index == failAt ? IntPtr.Zero : new IntPtr(index + 1);
            }, hook => released.Add(hook)))
            {
                Assert.IsFalse(monitor.Start());
                Assert.IsFalse(monitor.IsActive);
                Assert.IsFalse(KeyboardFocusMonitor.IsRunning);
                Assert.AreEqual(failAt, released.Count);
                fail = false;
                Assert.IsTrue(monitor.Start());
                Assert.IsTrue(monitor.IsActive);
                Assert.IsTrue(KeyboardFocusMonitor.IsRunning);
                int before = registrations;
                Assert.IsTrue(monitor.Start());
                Assert.AreEqual(before, registrations);
            }
            Assert.AreEqual(failAt + 3, released.Count);
            Assert.IsFalse(KeyboardFocusMonitor.IsRunning);
        }
    }
}
