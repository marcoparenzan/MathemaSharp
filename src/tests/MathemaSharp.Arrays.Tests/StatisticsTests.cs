using System.Numerics;
using MathemaSharp.Arrays;
using MathemaSharp.Kernels;

namespace MathemaSharp.Arrays.Tests;

/// <summary>Order statistics, differences, integrals, histograms, covariance, sorting and searching. Expected values are NumPy's.</summary>
public class StatisticsTests
{
    static NDArray<double> A => NDArray<double>.From([3, 1, 4, 1, 5, 9, 2, 6, 5, 3, 5, 8], 3, 4);
    static NDArray<double> Positions => NDArray<double>.Vector(0, 1, 3, 6);

    static void Close(double[] expected, NDArray<double> actual)
    {
        var values = actual.ToArray();
        Assert.Equal(expected.Length, values.Length);
        for (int i = 0; i < values.Length; i++) Assert.Equal(expected[i], values[i], 1e-12);
    }

    [Fact]
    public void Median_and_quantiles_over_axes()
    {
        Close([5, 3, 4, 6], A.Median([0]));
        Close([4.5], A.Median());
        var quantiles = A.Quantile([0.25, 0.9], [1]);
        Assert.Equal([2, 3], quantiles.Shape.ToArray());
        Close([1, 4.25, 4.5, 3.7, 8.1, 7.1], quantiles);
    }

    [Fact]
    public void Differences_gradient_and_trapezoid()
    {
        Close([5, -6, -11, 11, 4, 1], A.Difference(2));
        Close([-1, 0.25, 0, -1.5, 2, -0.75, -0.75, 2, -1, 0, 1.25, 1.5], A.Gradient(2.0, 1));
        Close([-2, -5.0 / 6, 0.5, -1, 4, 1.5, -47.0 / 30, 4.0 / 3, -2, -1, 1, 1], A.Gradient(Positions, 1));
        Close([4.5, 5.5, 3.25, 5.25], A.Trapezoid(0.5, 0));
        Close([14.5, 30, 31.5], A.Trapezoid(Positions, 1));
    }

    [Fact]
    public void Histogram_closes_the_last_bin() => Assert.Equal([3L, 3, 6], A.Histogram<double>([1, 3, 5, 9]));

    [Fact]
    public void Covariance_and_correlation_of_the_rows()
    {
        var covariance = A.Covariance();
        Close([2.25, -23.0 / 6, -5.0 / 12, -23.0 / 6, 25.0 / 3, -11.0 / 6, -5.0 / 12, -11.0 / 6, 4.25], covariance);
        Close([1, -0.8852704127574261, -0.13474201390907387, -0.8852704127574261, 1, -0.30806161848616215,
            -0.13474201390907387, -0.30806161848616215, 1], covariance.Correlation());
    }

    [Fact]
    public void Variance_without_degrees_of_freedom_is_numpys()
    {
        Assert.Equal(double.PositiveInfinity, NDArray<double>.Vector(1, 2).Variance(ddof: 2).Item);
        Assert.True(double.IsNaN(NDArray<double>.Vector(1, 1).Variance(ddof: 2).Item));
    }

    [Fact]
    public void Sorting_along_an_axis()
    {
        Assert.Equal([1.0, 1, 3, 4, 2, 5, 6, 9, 3, 5, 5, 8], A.Sort().ToArray());
        Assert.Equal([1L, 3, 0, 2, 2, 0, 3, 1, 1, 0, 2, 3], A.ArgSort().ToArray());
        var complex = NDArray<Complex>.Vector(new(2, 1), new(1, 5), new(1, 2));
        Assert.Equal([new Complex(1, 2), new Complex(1, 5), new Complex(2, 1)], complex.Sort().ToArray());
        Assert.Equal([2L, 1, 0], complex.ArgSort().ToArray());
    }

    [Fact]
    public void Binary_search_from_either_side()
    {
        var sorted = NDArray<int>.Vector(1, 3, 3, 7);
        var values = NDArray<int>.Vector(0, 3, 9);
        Assert.Equal([0L, 1, 4], sorted.SearchSorted(values).ToArray());
        Assert.Equal([0L, 3, 4], sorted.SearchSorted(values, SearchSide.Right).ToArray());
    }

    [Fact]
    public void Truth_positions_and_running_totals()
    {
        var a = NDArray<int>.From([0, 2, 0, 0, 0, 0], 2, 3);
        Assert.Equal([true, false], a.Any([1]).ToArray());
        Assert.Equal([false, false, false], a.All([0]).ToArray());
        Assert.Equal([1L, 0], a.CountNonZero([1]).ToArray());
        Assert.Equal(1L, a.ArgMax().Item);
        Assert.Equal([0L, 1, 0], a.ArgMin([0]).ToArray());
        Assert.Equal([0, 2, 2, 2, 2, 2], a.CumulativeSum().ToArray());
        var transposed = a.Transpose();
        Assert.Equal([0, 0, 2, 2, 2, 2], transposed.CumulativeSum().ToArray());
    }
}
