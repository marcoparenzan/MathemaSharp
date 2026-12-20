// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
namespace MathemaSharp.Circuits.Tests;

public class NonlinearTests
{
    private const double Vt = 8.617333262e-5 * 300;

    private static DcSolution Dc(params string[] lines) => CircuitAnalysis.Dc(Netlist.Parse(lines));

    [Fact]
    public void DiodeFollowsTheShockleyEquationAndKirchhoff()
    {
        var s = Dc("V1 a 0 5", "R1 a d 1k", "D1 d 0 is=1e-12 n=1.5");
        double v = s.NodeVoltages["d"], i = s.Parts["D1"].Current;
        Assert.Equal(1e-12 * (Math.Exp(v / (1.5 * Vt)) - 1), i, 1e-9);
        Assert.Equal((5 - v) / 1000, i, 1e-9);
    }

    [Fact]
    public void ReverseDiodeAndBreakdown()
    {
        Assert.True(Math.Abs(Dc("V1 a 0 -10", "R1 a d 1k", "D1 d 0").Parts["D1"].Current) < 2e-11);
        var zener = Dc("V1 a 0 -12", "R1 a d 1k", "D1 d 0 bv=5.1");
        Assert.InRange(zener.NodeVoltages["d"], -5.3, -5.0);
        Assert.Equal((-12 - zener.NodeVoltages["d"]) / 1000, zener.Parts["D1"].Current, 1e-9);
    }

    [Fact]
    public void BipolarInTheActiveRegionAndSaturated()
    {
        var s = Dc("V1 vcc 0 10", "R1 vcc b 930k", "R2 vcc c 4k", "Q1 c b 0 npn bf=100");
        double ib = (10 - s.NodeVoltages["b"]) / 930e3;
        Assert.Equal(100, s.Parts["Q1"].Current / ib, 0.01);
        var on = Dc("V1 vcc 0 10", "R1 vcc b 10k", "R2 vcc c 4k", "Q1 c b 0 npn bf=100");
        Assert.InRange(on.NodeVoltages["c"], 0.0, 0.2);
    }

    [Fact]
    public void PnpMirrorsNpn()
    {
        var n = Dc("V1 vcc 0 10", "R1 vcc b 930k", "R2 vcc c 4k", "Q1 c b 0 npn");
        var p = Dc("V1 vcc 0 -10", "R1 vcc b 930k", "R2 vcc c 4k", "Q1 c b 0 pnp");
        Assert.Equal(-n.NodeVoltages["c"], p.NodeVoltages["c"], 1e-6);
        Assert.Equal(-n.Parts["Q1"].Current, p.Parts["Q1"].Current, 1e-9);
    }

    [Fact]
    public void MosfetAndJfetSquareLaws()
    {
        var saturated = Dc("V1 d 0 10", "V2 g 0 3", "M1 d g 0 nmos k=2m vt=1");
        Assert.Equal(4e-3, saturated.Parts["M1"].Current, 1e-9);
        var triode = Dc("V1 d 0 0.5", "V2 g 0 3", "M1 d g 0 k=2m vt=1");
        Assert.Equal(2e-3 * (2 * 0.5 - 0.125), triode.Parts["M1"].Current, 1e-9);
        var backwards = Dc("V1 s 0 0.5", "V2 g 0 3", "M1 0 g s k=2m vt=1");
        Assert.True(backwards.Parts["M1"].Current < 0);
        var jfet = Dc("V1 d 0 10", "J1 d 0 0 njf idss=8m vp=-4");
        Assert.Equal(8e-3, jfet.Parts["J1"].Current, 1e-9);
        var pmos = Dc("V1 d 0 -10", "V2 g 0 -3", "M1 d g 0 pmos k=2m vt=1");
        Assert.Equal(-4e-3, pmos.Parts["M1"].Current, 1e-9);
    }

    [Fact]
    public void SmallSignalGainIsTransconductanceTimesLoad()
    {
        // gm = k (vgs - vt) = 2 mA/V, load 2 kΩ: gain -4
        var s = CircuitAnalysis.Ac(Netlist.Parse(["V1 vdd 0 12", "V2 g 0 2", "V3 in g ac(1,0)", "R1 vdd d 2k", "M1 d in 0 k=2m vt=1"]), [1000]);
        Assert.Equal(-4, s.NodeVoltages["d"][0].Real, 1e-6);
    }

    [Fact]
    public void HalfWaveRectifier()
    {
        var s = CircuitAnalysis.Transient(Netlist.Parse(["V1 a 0 sin(0,10,50)", "D1 a b", "R1 b 0 1k"]), 1e-4, 0.04);
        Assert.InRange(s.NodeVoltages["b"].Max(), 9.0, 9.5);
        Assert.InRange(s.NodeVoltages["b"].Min(), -1e-6, 0.0);
    }

    [Fact]
    public void BridgeRectifierWithCapacitor()
    {
        var s = CircuitAnalysis.Transient(Netlist.Parse(
            ["V1 a b sin(0,12,50)", "D1 a p", "D2 b p", "D3 0 a", "D4 0 b", "C1 p 0 1000u", "R1 p 0 100"]), 5e-5, 0.1);
        var late = s.NodeVoltages["p"][^400..];
        Assert.InRange(late.Max(), 10, 11);
        Assert.InRange(late.Max() - late.Min(), 0.5, 1.2);
    }

    [Theory]
    [InlineData("D1 a")]
    [InlineData("D1 a 0 zz=1")]
    [InlineData("Q1 c b e nmos")]
    [InlineData("M1 d g s k=-1")]
    public void BadDeviceLinesAreRefused(string line) => Assert.Throws<FormatException>(() => Netlist.Parse([line]));
}
