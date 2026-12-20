namespace MathemaSharp.Circuits.Tests;

public class CircuitTests
{
    private static DcSolution Dc(params string[] lines) => CircuitAnalysis.Dc(Netlist.Parse(lines));

    private static void Close(double expected, double actual, double relative = 1e-9) =>
        Assert.True(Math.Abs(expected - actual) <= relative * Math.Max(Math.Abs(expected), 1e-12), $"{actual} instead of {expected}");

    [Fact]
    public void LoadedDividerAndPassiveSigns()
    {
        var s = Dc("V1 top 0 12", "R1 top mid 10k", "R2 mid 0 10k", "RL mid 0 1k");
        Close(1, s.NodeVoltages["mid"]);
        Close(-1.1e-3, s.Parts["V1"].Current);
        Assert.InRange(s.Parts.Values.Sum(p => p.Power), -1e-15, 1e-15);
    }

    [Fact]
    public void AllControlledSources()
    {
        var s = Dc("V1 a 0 1", "R1 a 0 1k", "F1 b 0 V1 3", "R2 b 0 2k", "H1 c 0 V1 4k", "R3 c 0 1k", "G1 0 d a 0 2m", "R4 d 0 500", "E1 e 0 a 0 7", "R5 e 0 1k");
        Close(6, s.NodeVoltages["b"]);
        Close(-4, s.NodeVoltages["c"]);
        Close(1, s.NodeVoltages["d"]);
        Close(7, s.NodeVoltages["e"]);
    }

    [Fact]
    public void CubeOfResistors()
    {
        int[][] edges = [[1, 2], [2, 3], [3, 4], [4, 1], [5, 6], [6, 0], [0, 8], [8, 5], [1, 5], [2, 6], [3, 0], [4, 8]];
        var lines = edges.Select((e, k) => $"R{k} {e[0]} {e[1]} 1k").Prepend("I1 0 1 1").ToArray();
        Close(5000.0 / 6, Dc(lines).NodeVoltages["1"]);
    }

    [Theory]
    [InlineData("V1 a 0 5", "R1 b c 1k")]
    [InlineData("V1 a 0 5", "V2 a 0 6")]
    public void NoSolutionIsAnError(string first, string second) => Assert.Throws<CircuitException>(() => Dc(first, second));

    [Fact]
    public void VeryDifferentConductancesAreNotSingular() => Close(5, Dc("V1 a 0 5", "R1 a b 1m", "R2 b 0 1000meg").NodeVoltages["b"], 1e-6);

    [Theory]
    [InlineData("R1 a 0 0")]
    [InlineData("X1 a 0 1")]
    [InlineData("R1 a 0 1k 2")]
    [InlineData("F1 a 0 R9 2")]
    [InlineData("R1 a 0 sin(0,1,50)")]
    public void BadLinesAreRejected(string line) => Assert.Throws<FormatException>(() => Netlist.Parse(line));

    [Fact]
    public void RcChargeIsSecondOrderWithTrapezoidsAndFirstOrderWithEuler()
    {
        var netlist = Netlist.Parse(["V1 in 0 step(0,5,0)", "R1 in out 1k", "C1 out 0 1u"]);
        double Error(double step, Integration method)
        {
            var s = CircuitAnalysis.Transient(netlist, step, 5e-3, method);
            return s.Time.Select((t, k) => Math.Abs(s.NodeVoltages["out"][k] - 5 * (1 - Math.Exp(-t / 1e-3)))).Max();
        }
        Assert.InRange(Error(1e-4, Integration.Trapezoidal) / Error(5e-5, Integration.Trapezoidal), 3.8, 4.2);
        Assert.InRange(Error(1e-5, Integration.BackwardEuler) / Error(5e-6, Integration.BackwardEuler), 1.9, 2.1);
    }

    [Fact]
    public void RlcRingingMatchesTheFormula()
    {
        double r = 10, l = 1e-3, c = 1e-6, alpha = r / (2 * l), wd = Math.Sqrt(1 / (l * c) - alpha * alpha);
        var s = CircuitAnalysis.Transient(Netlist.Parse(["V1 a 0 step(0,1,0)", "R1 a b 10", "L1 b c 1m", "C1 c 0 1u"]), 1e-7, 1e-3);
        for (int k = 0; k < s.Time.Length; k += 100)
        {
            double t = s.Time[k], expected = 1 - Math.Exp(-alpha * t) * (Math.Cos(wd * t) + alpha / wd * Math.Sin(wd * t));
            Assert.InRange(s.NodeVoltages["c"][k] - expected, -1e-5, 1e-5);
        }
    }

    [Fact]
    public void InitialConditions()
    {
        var s = CircuitAnalysis.Transient(Netlist.Parse(["C1 a 0 1u ic=10", "R1 a 0 1k"]), 1e-6, 1e-3);
        Close(10, s.NodeVoltages["a"][0], 1e-8);
        Assert.Equal(10, s.Voltages["C1"][0]);
        Close(10 * Math.Exp(-1), s.NodeVoltages["a"][^1], 1e-6);
    }

    [Fact]
    public void ParallelCapacitorsShareTheCurrentFromTheStart()
    {
        var s = CircuitAnalysis.Transient(Netlist.Parse(["V1 a 0 step(0,5,0)", "R1 a b 1k", "C1 b 0 1u", "C2 b 0 3u"]), 1e-6, 4e-3);
        Close(1.25e-3, s.Currents["C1"][0], 1e-5);
        Close(3.75e-3, s.Currents["C2"][0], 1e-5);
        Close(5 * (1 - Math.Exp(-1)), s.NodeVoltages["b"][^1], 1e-6);
    }

    [Fact]
    public void AnInductorHasTheWholeStepAtTheStart()
    {
        var s = CircuitAnalysis.Transient(Netlist.Parse(["V1 a 0 step(0,5,0)", "R1 a b 1", "L1 b c 1u", "C1 c 0 10u"]), 1e-7, 1e-6);
        Close(5, s.Voltages["L1"][0], 1e-4);
        Assert.InRange(s.Currents["C1"][0], -1e-6, 1e-6);
    }

    [Fact]
    public void ACapacitorAcrossAJumpingSourceStartsCharged()
    {
        var s = CircuitAnalysis.Transient(Netlist.Parse(["V1 a 0 step(0,5,0)", "C1 a 0 1u", "R1 a 0 1k"]), 1e-6, 1e-5);
        Close(5, s.Voltages["C1"][0]);
        Assert.All(s.Currents["C1"], i => Assert.InRange(i, -1e-9, 1e-9));
    }

    [Fact]
    public void AStiffNodeStartsFromItsInitialValue()
    {
        // time constant a thousand times shorter than the step
        var s = CircuitAnalysis.Transient(Netlist.Parse(["R1 a 0 1k", "C1 a 0 1n ic=1"]), 1e-3, 2e-3);
        Close(1, s.NodeVoltages["a"][0], 1e-5);
        Close(-1e-3, s.Currents["C1"][0], 1e-3);
    }

    [Fact]
    public void AcLowPassAndResonance()
    {
        var rc = CircuitAnalysis.Ac(Netlist.Parse(["V1 in 0 1", "R1 in out 1k", "C1 out 0 1u"]), [1000 / (2 * Math.PI)]);
        Close(1 / Math.Sqrt(2), rc.NodeVoltages["out"][0].Magnitude);
        Close(-Math.PI / 4, rc.NodeVoltages["out"][0].Phase);
        Close(rc.Currents["R1"][0].Real, rc.Currents["C1"][0].Real);
        var f0 = 1 / (2 * Math.PI * Math.Sqrt(1e-3 * 1e-6));
        var rlc = CircuitAnalysis.Ac(Netlist.Parse(["V1 a 0 ac(2,30)", "R1 a b 10", "L1 b c 1m", "C1 c 0 1u"]), [f0]);
        Close(0.2, rlc.Currents["L1"][0].Magnitude);
        Close(Math.PI / 6, rlc.Currents["L1"][0].Phase, 1e-6);
    }
}
