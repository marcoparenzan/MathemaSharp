// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using MathemaSharp.Arrays;

namespace MathemaSharp.Neural;

/// <summary>Sizes and noise schedule of a <see cref="Diffusion{T}"/>.</summary>
public sealed record DiffusionOptions<T>(int Dimension, int Steps = 100, int Hidden = 128, int Seed = 0) where T : IFloatingPointIeee754<T>
{
    /// <summary>The variance of the noise added at the first step; the schedule is linear up to <see cref="LastBeta"/>.</summary>
    public T FirstBeta { get; init; } = T.CreateChecked(1e-4);
    public T LastBeta { get; init; } = T.CreateChecked(0.1);
}

/// <summary>
/// A denoising diffusion probabilistic model (Ho, Jain and Abbeel, 2020) over vectors. Training: add a known amount of Gaussian noise to
/// an example and ask a network which noise it was. Generation: start from pure noise and remove the estimated noise one step at a time.
/// The network is a perceptron, so it suits points and very small images. Many vectors are a matrix [count, dimension].
/// </summary>
public sealed partial class Diffusion<T> : IModule<T> where T : IFloatingPointIeee754<T>
{
    const int TimeWidth = 16;
    readonly DiffusionOptions<T> options;
    readonly Perceptron<T> network;
    readonly T[] beta, kept;   // kept[t] = Π (1 − β), the share of the signal variance left after step t
    readonly Random random;

    public Diffusion(DiffusionOptions<T> options)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(options.Dimension, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.Steps, 2);
        if (!(options.FirstBeta > T.Zero && options.FirstBeta <= options.LastBeta && options.LastBeta < T.One))
            throw new ArgumentException("0 < FirstBeta ≤ LastBeta < 1 is expected.", nameof(options));
        this.options = options;
        random = new Random(options.Seed);
        network = new(new Random(options.Seed + 1), options.Dimension + TimeWidth, options.Hidden, options.Hidden, options.Hidden, options.Dimension);
        beta = new T[options.Steps];
        kept = new T[options.Steps];
        T product = T.One;
        for (int t = 0; t < options.Steps; t++)
        {
            beta[t] = options.FirstBeta + (options.LastBeta - options.FirstBeta) * T.CreateChecked(t) / T.CreateChecked(options.Steps - 1);
            product *= T.One - beta[t];
            kept[t] = product;
        }
    }

    public IEnumerable<Variable<T>> Parameters => network.Parameters;

    /// <summary>The share of the variance of an example still present after each forward step.</summary>
    public IReadOnlyList<T> SignalKept => kept;

    /// <summary>The network input: the noisy vector followed by sines and cosines of the step number.</summary>
    void Encode(Span<T> row, ReadOnlySpan<T> noisy, int step)
    {
        noisy.CopyTo(row);
        for (int k = 0; k < TimeWidth / 2; k++)
        {
            T angle = T.CreateChecked(step) * T.Pow(T.CreateChecked(1000), -T.CreateChecked(k) / T.CreateChecked(TimeWidth / 2));
            row[noisy.Length + 2 * k] = T.Sin(angle);
            row[noisy.Length + 2 * k + 1] = T.Cos(angle);
        }
    }

    /// <summary>The training loss of one batch drawn from the examples (rows of <paramref name="data"/>): mean squared error of the estimated noise.</summary>
    public Variable<T> Loss(NDArray<T> data, int batch)
    {
        ArgumentNullException.ThrowIfNull(data);
        int d = options.Dimension, width = d + TimeWidth;
        if (data.Rank != 2 || data.Shape[1] != d || data.Shape[0] == 0) throw new ArgumentException("Examples [count, Dimension] are expected.", nameof(data));
        var input = new T[batch * width];
        var noise = new T[batch * d];
        var noisy = new T[d];
        for (int n = 0; n < batch; n++)
        {
            int example = random.Next(data.Shape[0]);
            int t = random.Next(options.Steps);
            T signal = T.Sqrt(kept[t]), disorder = T.Sqrt(T.One - kept[t]);
            for (int i = 0; i < d; i++)
            {
                T e = Initialize.Normal<T>(random);
                noise[n * d + i] = e;
                noisy[i] = signal * data[example, i] + disorder * e;
            }
            Encode(input.AsSpan(n * width, width), noisy, t);
        }
        return network.Forward(Variable<T>.From(input, batch, width)).MeanSquaredError(Variable<T>.From(noise, batch, d));
    }

    /// <summary>Generates new vectors [count, Dimension]. With <paramref name="trace"/>, receives a copy of the whole batch after the listed
    /// number of denoising steps.</summary>
    public NDArray<T> Sample(int count, int seed = 0, Action<int, NDArray<T>>? trace = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        var r = new Random(seed);
        int d = options.Dimension, width = d + TimeWidth;
        var x = new T[count * d];
        for (int i = 0; i < x.Length; i++) x[i] = Initialize.Normal<T>(r);
        for (int t = options.Steps - 1; t >= 0; t--)
        {
            trace?.Invoke(options.Steps - 1 - t, NDArray<T>.From(x, count, d));
            var input = new T[count * width];
            for (int n = 0; n < count; n++) Encode(input.AsSpan(n * width, width), x.AsSpan(n * d, d), t);
            var noise = network.Forward(Variable<T>.From(input, count, width)).Value.AsSpan();
            T remove = beta[t] / T.Sqrt(T.One - kept[t]), scale = T.One / T.Sqrt(T.One - beta[t]), spread = t > 0 ? T.Sqrt(beta[t]) : T.Zero;
            for (int i = 0; i < x.Length; i++) x[i] = scale * (x[i] - remove * noise[i]) + spread * Initialize.Normal<T>(r);
        }
        var result = NDArray<T>.Wrap(x, count, d);
        trace?.Invoke(options.Steps, result);
        return result;
    }
}
