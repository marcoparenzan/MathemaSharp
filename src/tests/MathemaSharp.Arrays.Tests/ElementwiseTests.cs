using System.Numerics;
using MathemaSharp.Arrays;

namespace MathemaSharp.Arrays.Tests;

/// <summary>Select, decimal rounding and the complex reciprocal. Expected values are NumPy's.</summary>
public class ElementwiseTests
{
    [Fact]
    public void Select_broadcasts_the_condition_and_both_sources()
    {
        var condition = NDArray<bool>.From([true, false, false, true, true, false], 2, 3);
        var row = NDArray<long>.Vector(1, 2, 3);
        var scalar = NDArray<long>.Scalar(-1);
        var result = Elementwise.Select(condition, row, scalar);
        Assert.Equal([2, 3], result.Shape.ToArray());
        Assert.Equal([1L, -1, -1, 1, 2, -1], result.ToArray());
    }

    [Fact]
    public void Select_reads_views_through_their_strides()
    {
        var condition = NDArray<bool>.Vector(true, false, true).Flip(0);
        var left = NDArray<int>.Vector(1, 2, 3).Flip(0);
        var right = NDArray<int>.Vector(10, 20, 30);
        Assert.Equal([3, 20, 1], Elementwise.Select(condition, left, right).ToArray());
    }

    [Theory]
    [InlineData(2, new[] { 1.25, -2.68, 1234.5 })]
    [InlineData(-2, new[] { 0.0, -0.0, 1200.0 })]
    public void Round_scales_by_a_power_of_ten(int decimals, double[] expected)
        => Assert.Equal(expected, NDArray<double>.Vector(1.25, -2.675, 1234.5).Round(decimals).ToArray());

    [Fact]
    public void Reciprocal_is_numpys_and_not_the_quotient_of_one()
    {
        var value = new Complex<double>(0.1, -0.3);
        Assert.Equal(new Complex<double>(1.0000000000000002, 3.0), FusedComplex.Reciprocal(value));
        var zero = FusedComplex.Reciprocal(new Complex<double>(0, 0));
        Assert.True(double.IsNaN(zero.Real) && double.IsNaN(zero.Imaginary));
    }
}
