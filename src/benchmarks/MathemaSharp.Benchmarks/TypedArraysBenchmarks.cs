// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using BenchmarkDotNet.Attributes;
using MathemaSharp.Arrays;

/// <summary>The array cases of <see cref="ArraysBenchmarks"/> on <see cref="NDArray{T}"/> itself, with the same data: what NDSharp will cost
/// once it delegates, before its own dispatch.</summary>
[MemoryDiagnoser]
[InProcess]
public class TypedArraysBenchmarks
{
    NDArray<double> big = null!, line = null!, square = null!, small = null!;
    NDArray<float> big32 = null!;

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(7);
        double[] Values(int n) => Enumerable.Range(0, n).Select(_ => random.NextDouble() * 4 - 2).ToArray();
        big = NDArray<double>.Wrap(Values(1_000_000), 1000, 1000);
        big32 = big.ConvertChecked<double, float>();
        line = NDArray<double>.Wrap(Values(1000), 1000);
        square = NDArray<double>.Wrap(Values(512 * 512), 512, 512);
        small = NDArray<double>.Wrap(Values(4), 4);
    }

    [Benchmark] public NDArray<double> AddFloat64() => big + big;
    [Benchmark] public NDArray<float> AddFloat32() => big32 + big32;
    [Benchmark] public NDArray<double> MultiplyBroadcast() => big * line;
    [Benchmark] public NDArray<double> AddTransposed() => big.Transpose() + big;
    [Benchmark] public NDArray<double> Exp() => big.Exp();
    [Benchmark] public NDArray<double> SumAll() => big.Sum();
    [Benchmark] public NDArray<double> SumAxis0() => big.Sum([0]);
    [Benchmark] public NDArray<double> VarAxis1() => big.Variance([1]);
    [Benchmark] public NDArray<double> MatMul512() => square.MatMul(square);
    [Benchmark] public NDArray<double> AddSmall() => small + small;
    [Benchmark] public NDArray<double> SumSmall() => small.Sum();
    [Benchmark] public NDArray<double> SliceSmall() => small.View(1..3);
}
