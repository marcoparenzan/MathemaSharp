// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;

namespace MathemaSharp.Neural;

/// <summary>Sizes and noise schedule of a <see cref="Diffusion{T}"/>.</summary>
public sealed record DiffusionOptions(int Dimension, int Steps = 100, int Hidden = 128, double FirstBeta = 1e-4, double LastBeta = 0.1, int Seed = 0);

/// <summary>
/// A denoising diffusion probabilistic model (Ho, Jain and Abbeel, 2020) over vectors. Training: add a known amount of Gaussian noise to
/// an example and ask a network which noise it was. Generation: start from pure noise and remove the estimated noise one step at a time.
/// The network is a perceptron, so it suits points and very small images.
/// </summary>
public sealed class Diffusion<T> : IModule<T> where T : IFloatingPointIeee754<T>
{
    const int TimeWidth = 16;
    readonly DiffusionOptions options;
    readonly Perceptron<T> network;
    readonly double[] beta, kept;   // kept[t] = Π (1 − β), the share of the signal variance left after step t
    readonly Random random;

    public Diffusion(DiffusionOptions options)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(options.Dimension, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.Steps, 2);
        if (!(options.FirstBeta > 0 && options.FirstBeta <= options.LastBeta && options.LastBeta < 1))
            throw new ArgumentException("0 < FirstBeta ≤ LastBeta < 1 is expected.", nameof(options));
        this.options = options;
        random = new Random(options.Seed);
        network = new(new Random(options.Seed + 1), options.Dimension + TimeWidth, options.Hidden, options.Hidden, options.Hidden, options.Dimension);
        beta = new double[options.Steps];
        kept = new double[options.Steps];
        double product = 1;
        for (int t = 0; t < options.Steps; t++)
        {
            beta[t] = options.FirstBeta + (options.LastBeta - options.FirstBeta) * t / (options.Steps - 1);
            product *= 1 - beta[t];
            kept[t] = product;
        }
    }

    public IEnumerable<Tensor<T>> Parameters => network.Parameters;

    /// <summary>The share of the variance of an example still present after each forward step.</summary>
    public IReadOnlyList<double> SignalKept => kept;

    /// <summary>The network input: the noisy vector followed by sines and cosines of the step number.</summary>
    void Encode(Span<T> row, ReadOnlySpan<double> noisy, int step)
    {
        for (int i = 0; i < noisy.Length; i++) row[i] = T.CreateChecked(noisy[i]);
        for (int k = 0; k < TimeWidth / 2; k++)
        {
            double angle = step * Math.Pow(1000.0, -(double)k / (TimeWidth / 2));
            row[noisy.Length + 2 * k] = T.CreateChecked(Math.Sin(angle));
            row[noisy.Length + 2 * k + 1] = T.CreateChecked(Math.Cos(angle));
        }
    }

    /// <summary>The training loss of one batch drawn from the examples (rows of <paramref name="data"/>): mean squared error of the estimated noise.</summary>
    public Tensor<T> Loss(double[][] data, int batch)
    {
        int d = options.Dimension, width = d + TimeWidth;
        var input = new T[batch * width];
        var noise = new T[batch * d];
        var noisy = new double[d];
        for (int n = 0; n < batch; n++)
        {
            var x = data[random.Next(data.Length)];
            if (x.Length != d) throw new ArgumentException("Every example needs Dimension values.", nameof(data));
            int t = random.Next(options.Steps);
            for (int i = 0; i < d; i++)
            {
                double e = Initialize.Normal(random);
                noise[n * d + i] = T.CreateChecked(e);
                noisy[i] = Math.Sqrt(kept[t]) * x[i] + Math.Sqrt(1 - kept[t]) * e;
            }
            Encode(input.AsSpan(n * width, width), noisy, t);
        }
        return network.Forward(Tensor<T>.From(input, batch, width)).MeanSquaredError(Tensor<T>.From(noise, batch, d));
    }

    /// <summary>Generates new vectors. With <paramref name="trace"/>, receives the whole batch after the listed number of denoising steps.</summary>
    public double[][] Sample(int count, int seed = 0, Action<int, double[][]>? trace = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        var r = new Random(seed);
        int d = options.Dimension, width = d + TimeWidth;
        var x = Enumerable.Range(0, count).Select(_ => Enumerable.Range(0, d).Select(_ => Initialize.Normal(r)).ToArray()).ToArray();
        for (int t = options.Steps - 1; t >= 0; t--)
        {
            trace?.Invoke(options.Steps - 1 - t, x.Select(v => (double[])v.Clone()).ToArray());
            var input = new T[count * width];
            for (int n = 0; n < count; n++) Encode(input.AsSpan(n * width, width), x[n], t);
            var noise = network.Forward(Tensor<T>.From(input, count, width)).Data;
            double remove = beta[t] / Math.Sqrt(1 - kept[t]), scale = 1 / Math.Sqrt(1 - beta[t]), spread = t > 0 ? Math.Sqrt(beta[t]) : 0;
            for (int n = 0; n < count; n++)
                for (int i = 0; i < d; i++)
                    x[n][i] = scale * (x[n][i] - remove * double.CreateChecked(noise[n * d + i])) + spread * Initialize.Normal(r);
        }
        trace?.Invoke(options.Steps, x);
        return x;
    }
}
