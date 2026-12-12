// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using MathemaSharp.Arrays;
using Xunit;

namespace MathemaSharp.Neural.Tests;

public class AutogradTests
{
    /// <summary>A small network with most operations: its gradient against central differences, computed in the same number format.</summary>
    static double WorstRelativeError<T>(double step) where T : IFloatingPointIeee754<T>
    {
        var random = new Random(1);
        T[] Values(int n) => Initialize.Uniform(random, n, T.One);
        var images = Variable<T>.From(Values(2 * 1 * 6 * 6), 2, 1, 6, 6);
        var filters = Variable<T>.Parameter(Values(2 * 3 * 3), 2, 1, 3, 3);
        var bias = Variable<T>.Parameter(Values(2), 2);
        var weight = Variable<T>.Parameter(Values(8 * 3), 8, 3);
        var gain = Variable<T>.Parameter(Values(3), 3);
        var shift = Variable<T>.Parameter(Values(3), 3);
        int[] targets = [2, 0];
        Variable<T> Loss() => images.Conv2d(filters, bias).Gelu().MaxPool2d(2).Reshape(2, 8).MatMul(weight).LayerNorm(gain, shift).Tanh().CrossEntropy(targets);

        Loss().Backward();
        T h = T.CreateChecked(step);
        double worst = 0;
        foreach (var p in new[] { filters, bias, weight, gain, shift })
            for (int i = 0; i < p.Size; i++)
            {
                var values = p.Value.Buffer;
                T original = values[i];
                values[i] = original + h; T up = Loss().Item;
                values[i] = original - h; T down = Loss().Item;
                values[i] = original;
                double numeric = double.CreateChecked((up - down) / (h + h)), exact = double.CreateChecked(p.Grad.Buffer[i]);
                worst = Math.Max(worst, Math.Abs(numeric - exact) / Math.Max(1e-3, Math.Abs(exact)));
            }
        return worst;
    }

    [Fact]
    public void GradientsAgreeWithFiniteDifferences() => Assert.True(WorstRelativeError<double>(1e-6) < 1e-5);

    [Fact]
    public void GradientsAgreeInDecimal128() => Assert.True(WorstRelativeError<Decimal128>(1e-10) < 1e-9);

    [Fact]
    public void ASharedInputCollectsBothContributionsAndALongChainDoesNotOverflow()
    {
        var x = Variable<double>.Parameter([3], 1);
        (x * x + x).Backward();
        Assert.Equal(7, x.Grad.Item);
        x.ZeroGrad();
        var y = x;
        for (int i = 0; i < 100_000; i++) y = y.Scale(1);
        y.Backward();
        Assert.Equal(1, x.Grad.Item);
    }

    [Fact]
    public void GradientsAccumulateUntilCleared()
    {
        var x = Variable<double>.Parameter([2], 1);
        var y = x.Square();
        y.Backward();
        y.Backward();
        Assert.Equal(8, x.Grad.Item);
    }

    [Fact]
    public void ExtremeLogitsStayFinite()
    {
        var x = Variable<double>.Parameter([1000, -1000, 0, 999], 1, 4);
        var loss = x.CrossEntropy([1]);
        Assert.Equal(2000 + Math.Log(1 + Math.Exp(-1)), loss.Item, 9);
        loss.Backward();
        Assert.All(x.Grad.ToArray(), g => Assert.True(double.IsFinite(g)));
        Assert.Equal(1, x.Softmax().Value.ToArray().Sum(), 12);
    }

    /// <summary>Exclusive or is not linearly separable: it needs the hidden layer and therefore backpropagation through it.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LearnsExclusiveOr(bool adam)
    {
        var x = Variable<float>.From([0, 0, 0, 1, 1, 0, 1, 1], 4, 2);
        int[] y = [0, 1, 1, 0];
        var net = new Perceptron<float>(new Random(3), 2, 8, 2);
        Optimizer<float> optimizer = adam ? new Adam<float>(net.Parameters) { Rate = 0.05f } : new Sgd<float>(net.Parameters, 0.5f);
        float loss = 0;
        for (int i = 0; i < 300; i++)
        {
            optimizer.ZeroGrad();
            var l = net.Forward(x).CrossEntropy(y);
            loss = l.Item;
            l.Backward();
            optimizer.Step();
        }
        Assert.True(loss < 0.05f, $"{loss}");
    }

    [Fact]
    public void EveryFormatRunsTheSameNetwork()
    {
        double Run<T>() where T : IFloatingPointIeee754<T>
        {
            var net = new Perceptron<T>(new Random(5), 3, 4, 2);
            var x = Variable<T>.From(Initialize.Uniform(new Random(6), 6, T.One), 2, 3);
            var l = net.Forward(x).CrossEntropy([0, 1]);
            l.Backward();
            return double.CreateChecked(l.Item);
        }
        double expected = Run<double>();
        Assert.Equal(expected, Run<float>(), 5);
        Assert.Equal(expected, Run<Half>(), 1);
        Assert.Equal(expected, Run<Decimal32>(), 4);
        Assert.Equal(expected, Run<Decimal64>(), 10);
        Assert.Equal(expected, Run<Decimal128>(), 10);
    }

    [Fact]
    public void InvalidShapesAreRejected()
    {
        var a = Variable<double>.From(new double[6], 2, 3);
        var b = Variable<double>.From(new double[4], 2, 2);
        Assert.Throws<ArgumentException>(() => a.MatMul(b));
        Assert.Throws<ArgumentException>(() => a + b);
        Assert.Throws<ArgumentException>(() => Variable<double>.From(new double[5], 2, 3));
        Assert.Throws<ArgumentException>(() => a.Softmax(causal: true));
        Assert.Throws<InvalidOperationException>(a.Backward);
        Assert.Throws<InvalidOperationException>(() => Variable<double>.From([1], 1).Backward());
    }

    /// <summary>Broadcasting of both operands at once, checked against central differences.</summary>
    [Theory]
    [InlineData(new[] { 2, 1, 4 }, new[] { 3, 1 })]
    [InlineData(new[] { 3, 1 }, new[] { 1, 4 })]
    [InlineData(new[] { 4 }, new[] { 3, 4 })]
    [InlineData(new[] { 1 }, new[] { 2, 2 })]
    public void BroadcastGradientsAgreeWithFiniteDifferences(int[] left, int[] right)
    {
        var random = new Random(7);
        Variable<double> Leaf(int[] shape) => Variable<double>.Parameter(Initialize.Uniform(random, shape.Aggregate(1, (n, d) => n * d), 1.0), shape);
        var a = Leaf(left);
        var b = Leaf(right);
        Variable<double> Loss() => ((a + b) * (a - b)).Multiply(a).Tanh().Sum();
        Loss().Backward();
        foreach (var p in new[] { a, b })
        {
            Assert.Equal(p.Value.Shape.ToArray(), p.Grad.Shape.ToArray());
            for (int i = 0; i < p.Size; i++)
            {
                double original = p.Value.Buffer[i], h = 1e-6;
                p.Value.Buffer[i] = original + h; double up = Loss().Item;
                p.Value.Buffer[i] = original - h; double down = Loss().Item;
                p.Value.Buffer[i] = original;
                Assert.Equal((up - down) / (2 * h), p.Grad.Buffer[i], 1e-7);
            }
        }
    }

    [Fact]
    public void BatchDimensionsOfAMatrixProductBroadcast()
    {
        var random = new Random(8);
        var a = Variable<double>.Parameter(Initialize.Uniform(random, 2 * 1 * 3 * 4, 1.0), 2, 1, 3, 4);
        var b = Variable<double>.Parameter(Initialize.Uniform(random, 3 * 4 * 5, 1.0), 3, 4, 5);
        var c = a.MatMul(b);
        Assert.Equal([2, 3, 3, 5], c.Shape.ToArray());
        c.Square().Sum().Backward();
        double h = 1e-6;
        foreach (var p in new[] { a, b })
            for (int i = 0; i < p.Size; i++)
            {
                double original = p.Value.Buffer[i];
                p.Value.Buffer[i] = original + h; double up = a.MatMul(b).Square().Sum().Item;
                p.Value.Buffer[i] = original - h; double down = a.MatMul(b).Square().Sum().Item;
                p.Value.Buffer[i] = original;
                Assert.Equal((up - down) / (2 * h), p.Grad.Buffer[i], 1e-6);
            }
    }

    [Fact]
    public void AViewIsCopiedSoThatOptimisersCanWriteTheValues()
    {
        var table = NDArray<double>.Wrap([1, 2, 3, 4], 2, 2);
        var shared = Variable<double>.Parameter(table);
        var transposed = Variable<double>.Parameter(table.Transpose());
        Assert.Same(table.Buffer, shared.Value.Buffer);
        Assert.NotSame(table.Buffer, transposed.Value.Buffer);
        Assert.Equal([1.0, 3, 2, 4], transposed.Value.ToArray());
    }
}
