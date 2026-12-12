// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using BenchmarkDotNet.Attributes;
using MathemaSharp.Neural;
using NDSharp;

/// <summary>The cases of the arrays work (ARRAYS-PLAN.md), measured through the public APIs that exist before and after it:
/// NDSharp for arrays, Neural for a training step. The "done means" threshold of the plan refers to these.</summary>
[MemoryDiagnoser]
[InProcess] // the installed BenchmarkDotNet does not know the .NET 11 runtime for out-of-process runs
public class ArraysBenchmarks
{
    NDArray big = null!, big32 = null!, line = null!, square = null!, small = null!;
    Perceptron<float> net = null!;
    Adam<float> optimizer = null!;
    float[] inputs = [], targets = [];

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(7);
        double[] Values(int n) => Enumerable.Range(0, n).Select(_ => random.NextDouble() * 4 - 2).ToArray();
        big = NDArray.FromArray(Values(1_000_000), 1000, 1000);
        big32 = big.AsType(DType.Float32);
        line = NDArray.FromArray(Values(1000), 1000);
        square = NDArray.FromArray(Values(512 * 512), 512, 512);
        small = NDArray.FromArray(Values(4), 4);
        inputs = Values(64 * 8).Select(v => (float)v).ToArray();
        targets = Values(64 * 2).Select(v => (float)v).ToArray();
        net = new Perceptron<float>(random, 8, 32, 32, 2);
        optimizer = new Adam<float>(net.Parameters);
    }

    [Benchmark] public NDArray AddFloat64() => np.Add(big, big);
    [Benchmark] public NDArray AddFloat32() => np.Add(big32, big32);
    [Benchmark] public NDArray MultiplyBroadcast() => np.Multiply(big, line);
    [Benchmark] public NDArray AddTransposed() => np.Add(np.Transpose(big), big);
    [Benchmark] public NDArray Exp() => np.Exp(big);
    [Benchmark] public NDArray SumAll() => np.Sum(big);
    [Benchmark] public NDArray SumAxis0() => np.Sum(big, [0]);
    [Benchmark] public NDArray VarAxis1() => np.Var(big, [1]);
    [Benchmark] public NDArray MatMul512() => np.MatMul(square, square);
    [Benchmark] public NDArray AddSmall() => np.Add(small, small);
    [Benchmark] public NDArray SumSmall() => np.Sum(small);
    [Benchmark] public NDArray SliceSmall() => small.Get(new Slice(1, 3));

    [Benchmark]
    public float TrainStep()
    {
        optimizer.ZeroGrad();
        var loss = net.Forward(Variable<float>.From(inputs, 64, 8)).MeanSquaredError(Variable<float>.From(targets, 64, 2));
        loss.Backward();
        optimizer.Step();
        return loss.Item;
    }
}
