using ErgoSpeed.Device.Diagnostica;

namespace ErgoSpeed.Tests;

public class LogProbeTest
{
    [Fact]
    public void LeggeSoloLeRigheIn()
    {
        var log = "# sensore 0461:0020 in=65 out=9\n"
                + "    0,0053 OUT 00 24 46 00 00 00 00 00 00\n"
                + "    1,7974 IN  00 24 1B 00\n"
                + "\n"
                + "    3,5884 IN  00 24 1C 00\n"
                + "# fine: 2 report in 6 s\n";

        var report = LogProbe.LeggiReport(new StringReader(log)).ToList();

        Assert.Equal(2, report.Count);
        Assert.Equal(new byte[] { 0x00, 0x24, 0x1B, 0x00 }, report[0]);
        Assert.Equal(new byte[] { 0x00, 0x24, 0x1C, 0x00 }, report[1]);
    }

    [Fact]
    public void RigaInConEsadecimaleNonValido_Saltata()
    {
        var log = "    1,0000 IN  00 2\n    2,0000 IN  00 24\n";

        Assert.Single(LogProbe.LeggiReport(new StringReader(log)));
    }
}
