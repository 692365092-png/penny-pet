using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PennyPet.Tests
{
    public sealed partial class CoreBehaviorTests
    {

        [TestMethod]
        public void KeyboardPrivacyPolicy_RequiresExplicitAcknowledgement()
        {
            Assert.IsTrue(PetKeyboardPrivacyPolicy.RequiresFirstUseNotice(
                true, false));
            Assert.IsFalse(PetKeyboardPrivacyPolicy.ShouldStartHook(true, false));
            Assert.IsTrue(PetKeyboardPrivacyPolicy.ShouldStartHook(true, true));
            Assert.IsTrue(
                PetKeyboardPrivacyPolicy.ShouldDisableUnacknowledgedLegacyOptIn(
                    true, false));
            Assert.IsFalse(
                PetKeyboardPrivacyPolicy.ShouldSuppressOwnApplicationInput(
                    false, false));
            Assert.IsFalse(
                PetKeyboardPrivacyPolicy.ShouldSuppressOwnApplicationInput(
                    true, true));
            Assert.IsTrue(
                PetKeyboardPrivacyPolicy.ShouldSuppressOwnApplicationInput(
                    true, false));
        }

        [TestMethod]
        [DataRow("CredentialUIBroker", true)]
        [DataRow("LOGONUI", true)]
        [DataRow("consent", true)]
        [DataRow("Photoshop", false)]
        [DataRow("Notepad", false)]
        public void CredentialWindowsStayHiddenWithoutAutomation(string process, bool expected)
        {
            Assert.AreEqual(expected, PetKeyboardPrivacyPolicy.IsCredentialProcess(process));
        }

        [TestMethod]
        public void KeyDisplayAccumulator_AggregatesOnlyWithinItsTimeWindows()
        {
            KeyDisplayAccumulator accumulator = new KeyDisplayAccumulator();
            DateTime now = new DateTime(2030, 1, 1, 0, 0, 0,
                DateTimeKind.Utc);

            Assert.AreEqual("A", accumulator.Register("A", now));
            Assert.AreEqual("A*3", accumulator.Register("A",
                now.AddMilliseconds(200), 2));
            Assert.AreEqual("A", accumulator.Register("A",
                now.AddSeconds(2)));
            Assert.AreEqual("A*8", accumulator.RegisterAbsolute("A",
                now.AddMilliseconds(2200), 8));
            Assert.AreEqual("B*4", accumulator.RegisterAbsolute("B",
                now.AddMilliseconds(2300), 4));
            accumulator.Reset();
            Assert.AreEqual("B", accumulator.Register("B",
                now.AddMilliseconds(2400)));
        }
    }
}
