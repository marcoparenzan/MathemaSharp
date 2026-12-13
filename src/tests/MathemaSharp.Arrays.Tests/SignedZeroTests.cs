// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using Xunit;

namespace MathemaSharp.Arrays.Tests;

/// <summary>The sign of a zero result is NumPy's (2.5).</summary>
public class SignedZeroTests
{
    static long Bits(double value) => BitConverter.DoubleToInt64Bits(value);

    static NDArray<double> NegativeZeros(int n) => NDArray<double>.From(Enumerable.Repeat(-0.0, n).ToArray(), n);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(20)]
    public void SumMeanAndMedianStartFromPositiveZero(int n)
    {
        var a = NegativeZeros(n);
        Assert.Equal(Bits(0.0), Bits(a.Sum()[[]]));
        Assert.Equal(Bits(0.0), Bits(a.Mean()[[]]));
        Assert.Equal(Bits(0.0), Bits(a.Median()[[]]));
        Assert.Equal(Bits(-0.0), Bits(a.CumulativeSum()[[n - 1]]));
    }

    [Theory]
    [InlineData(1, -0.0)]
    [InlineData(5, 0.0)]
    public void TheLastQuantileKeepsOrLosesTheSignAsNumPyDoes(int n, double expected)
        => Assert.Equal(Bits(expected), Bits(NegativeZeros(n).Quantile([1.0])[[0]]));
}
