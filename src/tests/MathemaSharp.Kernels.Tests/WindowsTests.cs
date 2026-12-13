// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using Xunit;

namespace MathemaSharp.Kernels.Tests;

/// <summary>The window kernels against the definitions computed window by window, and against values printed by pandas 3.0.6.</summary>
public class WindowsTests
{
    delegate void WindowKernel<T>(ReadOnlySpan<T> src, ReadOnlySpan<int> start, ReadOnlySpan<int> end, int minCount, Span<T> dst);

    static (int[] Start, int[] End) Rolling(int n, int width)
        => (Enumerable.Range(0, n).Select(i => Math.Max(i + 1 - width, 0)).ToArray(), Enumerable.Range(1, n).ToArray());

    static void AgainstTheDefinition<T>(double tolerance) where T : IFloatingPointIeee754<T>
    {
        var random = new Random(3);
        var src = Enumerable.Range(0, 200).Select(i => i % 7 == 3 ? T.NaN : T.CreateChecked(Math.Round(random.NextDouble() * 20 - 10, 1))).ToArray();
        foreach (int width in new[] { 1, 2, 5, 40 })
        {
            var (start, end) = Rolling(src.Length, width);
            T[] Run(WindowKernel<T> kernel)
            {
                var dst = new T[src.Length];
                kernel(src, start, end, 1, dst);
                return dst;
            }
            T[] sum = Run(Windows.Sum), mean = Run(Windows.Mean), min = Run(Windows.Min), max = Run(Windows.Max), median = Run(Windows.Median), count = Run(Windows.Count);
            var variance = new T[src.Length];
            Windows.Variance<T>(src, start, end, 1, 1, variance);
            for (int i = 0; i < src.Length; i++)
            {
                var window = src[start[i]..end[i]].Where(v => !T.IsNaN(v)).Select(v => double.CreateChecked(v)).Order().ToArray();
                void Same(double expected, T actual)
                {
                    double value = double.CreateChecked(actual);
                    Assert.True(double.IsNaN(expected) ? double.IsNaN(value) : Math.Abs(expected - value) <= tolerance, $"width {width}, position {i}: {expected} vs {value}");
                }
                bool none = window.Length == 0;
                double average = none ? double.NaN : window.Average();
                Same(window.Length, count[i]);
                Same(none ? double.NaN : window.Sum(), sum[i]);
                Same(average, mean[i]);
                Same(none ? double.NaN : window[0], min[i]);
                Same(none ? double.NaN : window[^1], max[i]);
                Same(none ? double.NaN : (window[(window.Length - 1) / 2] + window[window.Length / 2]) / 2, median[i]);
                Same(window.Length < 2 ? double.NaN : window.Sum(v => (v - average) * (v - average)) / (window.Length - 1), variance[i]);
            }
        }
    }

    [Fact] public void DoubleWindowsAgreeWithTheDefinition() => AgainstTheDefinition<double>(1e-9);

    [Fact] public void SingleWindowsAgreeWithTheDefinition() => AgainstTheDefinition<float>(1e-2);

    static readonly double[] Spread = [1e9, 1, 2, 4, 8, double.NaN, 16, 3];

    [Fact]
    public void VarianceIsRecomputedWhenTheRunningSumCancels()
    {
        var (start, end) = Rolling(Spread.Length, 3);
        var dst = new double[Spread.Length];
        Windows.Variance<double>(Spread, start, end, 1, 1, dst);
        Assert.Equal([double.NaN, 4.99999999e+17, 3.333333323333334e+17, 2.333333333333333, 9.333333333333332, 7.9999999999999964, 32.0, 84.5], dst);
    }

    [Fact]
    public void ExponentialStatisticsAreThoseOfPandas()
    {
        var dst = new double[Spread.Length];
        Windows.ExponentialMean<double>(Spread, 0.5, adjust: false, ignoreNa: false, 0, dst);
        Assert.Equal([1000000000.0, 500000000.5, 250000001.25, 125000002.625, 62500005.3125, 62500005.3125, 15625013.328125, 7812508.1640625], dst);

        // pandas reaches alpha through the centre of mass, which changes its last digit
        Windows.ExponentialCovariance<double>(Spread, Spread, 1 / (1 + (1 - 0.3) / 0.3), adjust: true, ignoreNa: false, bias: false, 0, dst);
        Assert.Equal([double.NaN, 4.9999999900000006e+17, 2.716894968538812e+17, 1.644295293168766e+17, 1.0513504641349722e+17, 1.0513504641349722e+17,
            6.420765991251304e+16, 3.9806421116919896e+16], dst);
    }

    [Fact]
    public void BoundsMayNotMoveBackwards()
    {
        var dst = new double[2];
        Assert.Throws<ArgumentException>(() => Windows.Sum<double>(new double[3], [1, 0], [2, 3], 1, dst));
    }

    [Fact]
    public void ComomentsSkipPairsThatAreNotFinite()
    {
        var moments = Statistics.Comoments<double>([1, 2, double.NaN, 3, 4], [2, 4, 1, double.PositiveInfinity, 8]);
        Assert.Equal(3, moments.Count);
        Assert.Equal(1.0, moments.Correlation, 12);
        Assert.Equal(14.0 / 3, moments.Covariance(), 12);
        Assert.True(double.IsNaN(Statistics.Comoments<double>([1, 1], [1, 2]).Correlation));
    }
}
