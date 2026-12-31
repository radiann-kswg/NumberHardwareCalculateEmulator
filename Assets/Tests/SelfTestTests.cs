using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace NumberHardware
{
    public class SelfTestTests
    {
        [Test]
        public void T1_T2_WebMatchesEditor()
        {
            Assert.AreEqual("SELFTEST  ADD8 65536 (OV 16384)  MUL8 65536 (OV 62463)  盤 8  不一致 0",
                SelfTest.Run(Fixture.X0, (JArray)Fixture.Boards["boards"]));
        }

        [Test]
        public void T2_ChecksExpectedResultsAndCoverage()
        {
            var boards = (JArray)Fixture.Boards["boards"].DeepClone();
            boards[0]["signals"]["B2"]["ov"] = true;
            boards[1]["signals"]["A1"]["word"] = 0;
            StringAssert.EndsWith("不一致 2", SelfTest.Run(Fixture.X0, boards));
            boards.RemoveAt(0);
            StringAssert.EndsWith("盤 7  不一致 2", SelfTest.Run(Fixture.X0, boards));
        }
    }
}
