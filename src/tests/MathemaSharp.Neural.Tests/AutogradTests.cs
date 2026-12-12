// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using Xunit;

namespace MathemaSharp.Neural.Tests;

public class AutogradTests
{
    /// <summary>A small network with most operations: its gradient against central differences, computed in the same number format.</summary>
    static double WorstRelativeError<T>(double step) where T : IFloatingPointIeee754<T>
    {
        var random = new Random(1);
        T[] Values(int n) => Initialize.Uniform<T>(random, n, 1);
        var images = Tensor<T>.From(Values(2 * 1 * 6 * 6), 2, 1, 6, 6);
        var filters = Tensor<T>.Parameter(Values(2 * 3 * 3), 2, 1, 3, 3);
        var bias = Tensor<T>.Parameter(Values(2), 2);
        var weight = Tensor<T>.Parameter(Values(8 * 3), 8, 3);
        var gain = Tensor<T>.Parameter(Values(3), 3);
        var shift = Tensor<T>.Parameter(Values(3), 3);
        int[] targets = [2, 0];
        Tensor<T> Loss() => images.Conv2d(filters, bias).Gelu().MaxPool2d(2).Reshape(2, 8).MatMul(weight).LayerNorm(gain, shift).Tanh().CrossEntropy(targets);

        Loss().Backward();
        T h = T.CreateChecked(step);
        double worst = 0;
        foreach (var p in new[] { filters, bias, weight, gain, shift })
            for (int i = 0; i < p.Length; i++)
            {
                T original = p.Data[i];
                p.Data[i] = original + h; T up = Loss().Item;
                p.Data[i] = original - h; T down = Loss().Item;
                p.Data[i] = original;
                double numeric = double.CreateChecked((up - down) / (h + h)), exact = double.CreateChecked(p.Grad[i]);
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
        var x = Tensor<double>.Parameter([3], 1);
        (x * x + x).Backward();
        Assert.Equal(7, x.Grad[0]);
        x.ZeroGrad();
        var y = x;
        for (int i = 0; i < 100_000; i++) y = y.Scale(1);
        y.Backward();
        Assert.Equal(1, x.Grad[0]);
    }

    [Fact]
    public void GradientsAccumulateUntilCleared()
    {
        var x = Tensor<double>.Parameter([2], 1);
        var y = x.Square();
        y.Backward();
        y.Backward();
        Assert.Equal(8, x.Grad[0]);
    }

    [Fact]
    public void ExtremeLogitsStayFinite()
    {
        var x = Tensor<double>.Parameter([1000, -1000, 0, 999], 1, 4);
        var loss = x.CrossEntropy([1]);
        Assert.Equal(2000 + Math.Log(1 + Math.Exp(-1)), loss.Item, 9);
        loss.Backward();
        Assert.All(x.Grad, g => Assert.True(double.IsFinite(g)));
        Assert.Equal(1, x.Softmax().Data.Sum(), 12);
    }

    /// <summary>Exclusive or is not linearly separable: it needs the hidden layer and therefore backpropagation through it.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LearnsExclusiveOr(bool adam)
    {
        var x = Tensor<float>.From([0, 0, 0, 1, 1, 0, 1, 1], 4, 2);
        int[] y = [0, 1, 1, 0];
        var net = new Perceptron<float>(new Random(3), 2, 8, 2);
        Optimizer<float> optimizer = adam ? new Adam<float>(net.Parameters, 0.05) : new Sgd<float>(net.Parameters, 0.5f);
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
            var x = Tensor<T>.From(Initialize.Uniform<T>(new Random(6), 6, 1), 2, 3);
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
        var a = Tensor<double>.From(new double[6], 2, 3);
        var b = Tensor<double>.From(new double[4], 2, 2);
        Assert.Throws<ArgumentException>(() => a.MatMul(b));
        Assert.Throws<ArgumentException>(() => a + b);
        Assert.Throws<ArgumentException>(() => Tensor<double>.From(new double[5], 2, 3));
        Assert.Throws<ArgumentException>(() => a.Softmax(causal: true));
        Assert.Throws<InvalidOperationException>(a.Backward);
        Assert.Throws<InvalidOperationException>(() => Tensor<double>.From([1], 1).Backward());
    }
}
