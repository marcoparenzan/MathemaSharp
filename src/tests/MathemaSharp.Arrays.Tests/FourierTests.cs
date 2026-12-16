// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using Xunit;

namespace MathemaSharp.Arrays.Tests;

public sealed class FourierTests
{
    // against the definition of the transform, then there and back, in the number type itself
    static void Check<T>(double tolerance) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        foreach (int n in new[] { 1, 4, 5, 8, 12 })
        {
            var values = Enumerable.Range(0, 2 * n).Select(i => T.CreateChecked((i * 7 % 11 - 5) / 4.0)).ToArray();
            var a = NDArray<T>.Wrap(values, 2, n);
            var spectrum = a.Fft();
            for (int row = 0; row < 2; row++)
                for (int k = 0; k < n; k++)
                {
                    double re = 0, im = 0;
                    for (int j = 0; j < n; j++)
                    {
                        double x = double.CreateChecked(values[row * n + j]), angle = -2 * Math.PI * j * k / n;
                        re += x * Math.Cos(angle); im += x * Math.Sin(angle);
                    }
                    Assert.Equal(re, double.CreateChecked(spectrum[row, k].Real), tolerance);
                    Assert.Equal(im, double.CreateChecked(spectrum[row, k].Imaginary), tolerance);
                }
            var back = spectrum.Ifft();
            var real = a.Rfft().Irfft(n);
            for (int row = 0; row < 2; row++)
                for (int j = 0; j < n; j++)
                {
                    double x = double.CreateChecked(values[row * n + j]);
                    Assert.Equal(x, double.CreateChecked(back[row, j].Real), tolerance);
                    Assert.Equal(x, double.CreateChecked(real[row, j]), tolerance);
                }
        }
    }

    [Fact]
    public void TheTransformIsTheDefinitionInEveryBinaryAndDecimalFormat()
    {
        Check<float>(1e-4); Check<double>(1e-12); Check<Half>(5e-2);
        Check<Decimal32>(1e-4); Check<Decimal64>(1e-12); Check<Decimal128>(1e-12);
    }

    [Fact]
    public void AxisCroppingPaddingAndNorms()
    {
        var a = NDArray<double>.Wrap([1, 2, 3, 4, 5, 6], 3, 2);
        var first = a.Rfft(axis: 0);
        Assert.Equal(new[] { 2, 2 }, first.Shape.ToArray());
        Assert.Equal(9, first[0, 0].Real, 1e-12);
        Assert.Equal(12, first[0, 1].Real, 1e-12);
        Assert.Equal(3, a.Fft(n: 2, axis: 0)[1, 1].Real * -1.5, 1e-12);   // crop: (2 − 4) · −1.5
        Assert.Equal(new[] { 3, 5 }, a.Fft(n: 5).Shape.ToArray());
        Assert.Equal(3 / Math.Sqrt(2), a.Fft(norm: Kernels.FourierNorm.Ortho)[0, 0].Real, 1e-12);
        Assert.Equal(1.5, a.Fft(norm: Kernels.FourierNorm.Forward)[0, 0].Real, 1e-12);
        Assert.Throws<ArgumentOutOfRangeException>(() => a.Fft(n: 0));
        Assert.Empty(NDArray<double>.Zeros(0, 4).Fft().ToArray());
    }
}
