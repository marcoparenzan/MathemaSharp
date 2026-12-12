// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;

namespace MathemaSharp.Neural;

/// <summary>Seeded random starting values. <see cref="Random"/> gives <c>double</c>: each draw is converted to <c>T</c> where it is
/// taken, and everything after that is computed in <c>T</c>.</summary>
public static class Initialize
{
    /// <summary>Uniform in ±√(6 / fanIn) (He et al., 2015): keeps the size of the signal through rectified layers.</summary>
    public static T[] He<T>(Random random, int length, int fanIn) where T : IFloatingPointIeee754<T>
        => Uniform(random, length, T.Sqrt(T.CreateChecked(6) / T.CreateChecked(fanIn)));

    public static T[] Uniform<T>(Random random, int length, T limit) where T : IFloatingPointIeee754<T>
    {
        var a = new T[length];
        T two = T.CreateChecked(2);
        for (int i = 0; i < length; i++) a[i] = (two * T.CreateChecked(random.NextDouble()) - T.One) * limit;
        return a;
    }

    /// <summary>A standard normal sample (Box-Muller).</summary>
    public static T Normal<T>(Random random) where T : IFloatingPointIeee754<T>
    {
        // 1 − u is in (0, 1]; a narrow format must not round its smallest values to zero, whose logarithm is infinite
        T rest = T.Max(T.CreateChecked(1 - random.NextDouble()), T.Epsilon);
        return T.Sqrt(T.CreateChecked(-2) * T.Log(rest)) * T.Cos(T.Tau * T.CreateChecked(random.NextDouble()));
    }
}

/// <summary>Something with trainable parameters.</summary>
public interface IModule<T> where T : IFloatingPointIeee754<T>
{
    IEnumerable<Variable<T>> Parameters { get; }
}

/// <summary>y = x·W + b on the last dimension.</summary>
public sealed class Linear<T> : IModule<T> where T : IFloatingPointIeee754<T>
{
    public Linear(int inputs, int outputs, Random random)
    {
        Weight = Variable<T>.Parameter(Initialize.He<T>(random, inputs * outputs, inputs), inputs, outputs);
        Bias = Variable<T>.Parameter(Initialize.Uniform(random, outputs, T.Zero), outputs);
    }

    public Variable<T> Weight { get; }
    public Variable<T> Bias { get; }
    public IEnumerable<Variable<T>> Parameters => [Weight, Bias];
    public Variable<T> Forward(Variable<T> x) => x.MatMul(Weight) + Bias;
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

    public IEnumerable<Variable<T>> Parameters => layers.SelectMany(l => l.Parameters);

    public Variable<T> Forward(Variable<T> x)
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
        Filters = Variable<T>.Parameter(Initialize.He<T>(random, outputs * inputs * size * size, inputs * size * size), outputs, inputs, size, size);
        Bias = Variable<T>.Parameter(Initialize.Uniform(random, outputs, T.Zero), outputs);
    }

    public Variable<T> Filters { get; }
    public Variable<T> Bias { get; }
    public IEnumerable<Variable<T>> Parameters => [Filters, Bias];
    public Variable<T> Forward(Variable<T> x) => x.Conv2d(Filters, Bias, stride, padding);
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
        Gain = Variable<T>.Parameter(ones, width);
        Bias = Variable<T>.Parameter(zeros, width);
    }

    public Variable<T> Gain { get; }
    public Variable<T> Bias { get; }
    public IEnumerable<Variable<T>> Parameters => [Gain, Bias];
    public Variable<T> Forward(Variable<T> x) => x.LayerNorm(Gain, Bias);
}
