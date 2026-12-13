// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using BenchmarkDotNet.Attributes;
using MathemaSharp.Fluids;

/// <summary>The two solvers of Fluids, one time step each, through public members that return no grid (so the same source measures the
/// code before and after the grids changed type), and the vorticity field.</summary>
[MemoryDiagnoser]
[InProcess] // the installed BenchmarkDotNet does not know the .NET 11 runtime for out-of-process runs
public class FluidsBenchmarks
{
    CavityFlow<double> cavity = null!;
    LatticeBoltzmannD2Q9<double> lattice = null!;

    [GlobalSetup]
    public void Setup()
    {
        cavity = new CavityFlow<double>(81);
        cavity.Run(200);
        lattice = new LatticeBoltzmannD2Q9<double>(150, 200, 80, 16, 0.1);
        lattice.Run(200);
    }

    [Benchmark] public double CavityStep() => cavity.StepOnce();
    [Benchmark] public void LatticeStep() => lattice.StepOnce();
    [Benchmark] public object Vorticity() => lattice.Vorticity();
}
