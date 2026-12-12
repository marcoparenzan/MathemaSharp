// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;

namespace MathemaSharp.Neural;

/// <summary>Seeded random starting values.</summary>
public static class Initialize
{
    /// <summary>Uniform in ±√(6 / fanIn) (He et al., 2015): keeps the size of the signal through rectified layers.</summary>
    public static T[] He<T>(Random random, int length, int fanIn) where T : IFloatingPointIeee754<T> => Uniform<T>(random, length, Math.Sqrt(6.0 / fanIn));

    public static T[] Uniform<T>(Random random, int length, double limit) where T : IFloatingPointIeee754<T>
    {
        var a = new T[length];
        for (int i = 0; i < length; i++) a[i] = T.CreateChecked((2 * random.NextDouble() - 1) * limit);
        return a;
    }

    /// <summary>A standard normal sample (Box-Muller).</summary>
    public static double Normal(Random random) => Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
}

/// <summary>Something with trainable parameters.</summary>
public interface IModule<T> where T : IFloatingPointIeee754<T>
{
    IEnumerable<Tensor<T>> Parameters { get; }
}

/// <summary>y = x·W + b on the last dimension.</summary>
public sealed class Linear<T> : IModule<T> where T : IFloatingPointIeee754<T>
{
    public Linear(int inputs, int outputs, Random random)
    {
        Weight = Tensor<T>.Parameter(Initialize.He<T>(random, inputs * outputs, inputs), inputs, outputs);
        Bias = Tensor<T>.Parameter(Initialize.Uniform<T>(random, outputs, 0), outputs);
    }

    public Tensor<T> Weight { get; }
    public Tensor<T> Bias { get; }
    public IEnumerable<Tensor<T>> Parameters => [Weight, Bias];
    public Tensor<T> Forward(Tensor<T> x) => x.MatMul(Weight) + Bias;
}

/// <summary>Fully connected layers with a rectifier between them (a multilayer perceptron).</summary>
public sealed class Perceptron<T> : IModule<T> where T : IFloatingPointIeee754<T>
{
    readonly Linear<T>[] layers;

    public Perceptron(Random random, params int[] sizes)
    {
        if (sizes.Length < 2) throw new ArgumentException("At least the input and output sizes are required.", nameof(sizes));
        layers = Enumerable.Range(0, sizes.Length - 1).Select(i => new Linear<T>(sizes[i], sizes[i + 1], random)).ToArray();
    }

    public IEnumerable<Tensor<T>> Parameters => layers.SelectMany(l => l.Parameters);

    public Tensor<T> Forward(Tensor<T> x)
    {
        for (int i = 0; i < layers.Length; i++)
        {
            x = layers[i].Forward(x);
            if (i < layers.Length - 1) x = x.Relu();
        }
        return x;
    }
}

/// <summary>A convolution layer with square filters.</summary>
public sealed class Convolution2d<T> : IModule<T> where T : IFloatingPointIeee754<T>
{
    readonly int stride, padding;

    public Convolution2d(int inputs, int outputs, int size, Random random, int stride = 1, int padding = 0)
    {
        this.stride = stride; this.padding = padding;
        Filters = Tensor<T>.Parameter(Initialize.He<T>(random, outputs * inputs * size * size, inputs * size * size), outputs, inputs, size, size);
        Bias = Tensor<T>.Parameter(Initialize.Uniform<T>(random, outputs, 0), outputs);
    }

    public Tensor<T> Filters { get; }
    public Tensor<T> Bias { get; }
    public IEnumerable<Tensor<T>> Parameters => [Filters, Bias];
    public Tensor<T> Forward(Tensor<T> x) => x.Conv2d(Filters, Bias, stride, padding);
}

/// <summary>Layer normalisation with its learned gain and bias.</summary>
public sealed class Normalization<T> : IModule<T> where T : IFloatingPointIeee754<T>
{
    public Normalization(int width)
    {
        var ones = new T[width];
        Array.Fill(ones, T.One);
        var zeros = new T[width];
        Array.Fill(zeros, T.Zero);
        Gain = Tensor<T>.Parameter(ones, width);
        Bias = Tensor<T>.Parameter(zeros, width);
    }

    public Tensor<T> Gain { get; }
    public Tensor<T> Bias { get; }
    public IEnumerable<Tensor<T>> Parameters => [Gain, Bias];
    public Tensor<T> Forward(Tensor<T> x) => x.LayerNorm(Gain, Bias);
}
