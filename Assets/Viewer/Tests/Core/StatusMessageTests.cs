using MujocoViewer.Core;
using NUnit.Framework;

namespace MujocoViewer.Core.Tests
{
    public sealed class StatusMessageTests
    {
        [Test]
        public void AMessageExpiresAfterItsHoldTime()
        {
            var m = new StatusMessage(5.0);
            Assert.AreEqual("", m.Text(0.0));
            m.Set("destination refused: occupied", 10.0);
            Assert.AreEqual("destination refused: occupied", m.Text(14.9));
            Assert.AreEqual("", m.Text(15.1));
        }

        [Test]
        public void ANewMessageRestartsTheHoldAndClearEndsIt()
        {
            var m = new StatusMessage(5.0);
            m.Set("not connected", 0.0);
            m.Set("cancel refused: no goal", 4.0);
            Assert.AreEqual("cancel refused: no goal", m.Text(8.5));
            m.Clear();
            Assert.AreEqual("", m.Text(8.6));
        }

        [Test]
        public void AWarningWhoseNumbersChangeIsReportedOnce()
        {
            var before = new[] { "nothing has come for 1.2 s" };
            var now = new[] { "nothing has come for 1.4 s", "the run is over 1", "the run is over 2" };
            CollectionAssert.AreEqual(new[] { "the run is over 1" }, StatusMessage.Added(before, now));
        }
    }
}
