// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using MathemaSharp.Kernels;

namespace MathemaSharp.Arrays;

/// <summary>Order statistics, differences, integrals, histograms and covariance over arrays, with NumPy's rules. The arithmetic is that of
/// <c>MathemaSharp.Kernels</c>.</summary>
public static class ArrayStatistics
{
    /// <summary>The median along the chosen axes (all when null): the mean of the two middle values of an even count.</summary>
    public static NDArray<T> Median<T>(this NDArray<T> a, int[]? axes = null, bool keepDims = false, NanPolicy nan = NanPolicy.Propagate)
        where T : IFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(a);
        Span<bool> reduced = a.Rank <= 32 ? stackalloc bool[a.Rank] : new bool[a.Rank];
        ArrayReductions.ReducedAxes(a.Shape, axes, reduced, out _, out int count);
        var result = new T[count];
        if (count > 0)
        {
            var source = ArrayReductions.Lanes(a, reduced, out var lane, out _, out _);
            Kernels.Reductions.Median<T>(source, lane, result, nan, MedianAverage.Mean);
            ArrayReductions.PositiveZeros<T>(result);
        }
        return NDArray<T>.Owning(result, ArrayReductions.ResultShape(a.Shape, reduced, keepDims));
    }

    /// <summary>Quantiles at the probabilities <paramref name="q"/> (in [0, 1]) along the chosen axes. The probability axis comes first:
    /// the shape is <c>[q.Length]</c> followed by the reduced shape.</summary>
    public static NDArray<T> Quantile<T>(this NDArray<T> a, ReadOnlySpan<double> q, int[]? axes = null, bool keepDims = false,
        QuantileMethod method = QuantileMethod.Linear, NanPolicy nan = NanPolicy.Propagate) where T : IFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(a);
        Span<bool> reduced = a.Rank <= 32 ? stackalloc bool[a.Rank] : new bool[a.Rank];
        ArrayReductions.ReducedAxes(a.Shape, axes, reduced, out int length, out int count);
        if (length == 0 && count > 0) throw new ArgumentException("A quantile needs at least one element.", nameof(a));
        var result = new T[checked(q.Length * count)];
        if (count > 0)
        {
            var source = ArrayReductions.Lanes(a, reduced, out var lane, out _, out _);
            Statistics.Quantile<T>(source, lane, q, result, method, nan);
        }
        return NDArray<T>.Owning(result, [q.Length, .. ArrayReductions.ResultShape(a.Shape, reduced, keepDims)]);
    }

    /// <summary>Differences of neighbours along one axis, applied <paramref name="order"/> times; the axis gets shorter by that much.</summary>
    public static NDArray<T> Difference<T>(this NDArray<T> a, int order = 1, int axis = -1) where T : INumber<T>
    {
        ArgumentNullException.ThrowIfNull(a);
        int at = ShapeOps.NormalizeAxis(axis, a.Rank);
        var lane = Lane.ForRowMajorAxis(a.Shape, at);
        var shape = a.Shape.ToArray();
        shape[at] = Math.Max(shape[at] - order, 0);
        var result = new T[new Lane(shape[at], lane.Inner, lane.Outer).Total];
        Scans.Difference<T>(a.Contiguous(), lane, result, order);
        return NDArray<T>.Owning(result, shape);
    }

    /// <summary>The derivative along one axis of samples spaced <paramref name="spacing"/> apart: central differences inside, one-sided at
    /// the ends. The axis needs two elements.</summary>
    public static NDArray<T> Gradient<T>(this NDArray<T> a, T spacing, int axis) where T : IFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(a);
        var lane = Lane.ForRowMajorAxis(a.Shape, ShapeOps.NormalizeAxis(axis, a.Rank));
        var result = new T[a.Size];
        Statistics.Gradient<T>(a.Contiguous(), lane, spacing, result);
        return NDArray<T>.Owning(result, a.Shape.ToArray());
    }

    /// <summary>As above with the position of every sample along the axis.</summary>
    public static NDArray<T> Gradient<T>(this NDArray<T> a, NDArray<T> positions, int axis) where T : IFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(positions);
        var lane = Lane.ForRowMajorAxis(a.Shape, ShapeOps.NormalizeAxis(axis, a.Rank));
        var result = new T[a.Size];
        Statistics.Gradient<T>(a.Contiguous(), lane, positions.Contiguous(), result);
        return NDArray<T>.Owning(result, a.Shape.ToArray());
    }

    /// <summary>The trapezoidal rule along one axis, which disappears, for samples spaced <paramref name="spacing"/> apart.</summary>
    public static NDArray<T> Trapezoid<T>(this NDArray<T> a, T spacing, int axis = -1) where T : IFloatingPointIeee754<T>
    {
        var (lane, method, shape) = Integral(a, axis);
        var result = new T[lane.Count];
        Statistics.Trapezoid<T>(a.Contiguous(), lane, spacing, result, method);
        return NDArray<T>.Owning(result, shape);
    }

    /// <summary>As above with the position of every sample along the axis, one value per element of the axis.</summary>
    public static NDArray<T> Trapezoid<T>(this NDArray<T> a, NDArray<T> positions, int axis = -1) where T : IFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(positions);
        var (lane, method, shape) = Integral(a, axis);
        var result = new T[lane.Count];
        Statistics.Trapezoid<T>(a.Contiguous(), lane, positions.Contiguous(), result, method);
        return NDArray<T>.Owning(result, shape);
    }

    // NumPy forms the terms as a new contiguous array and sums it along the axis: pairwise only if the axis is the last that is not of length one.
    static (Lane Lane, SumMethod Method, int[] Shape) Integral<T>(NDArray<T> a, int axis)
    {
        ArgumentNullException.ThrowIfNull(a);
        int at = ShapeOps.NormalizeAxis(axis, a.Rank);
        var method = ShapeOps.SizeOf(a.Shape[(at + 1)..]) == 1 ? SumMethod.Pairwise : SumMethod.SequentialFromFirst;
        return (Lane.ForRowMajorAxis(a.Shape, at), method, [.. a.Shape[..at], .. a.Shape[(at + 1)..]]);
    }

    /// <summary>How many elements fall in each bin of the non-decreasing <paramref name="edges"/>; the last bin includes its upper edge,
    /// as NumPy's does. Values outside and NaN are not counted.</summary>
    public static long[] Histogram<T>(this NDArray<T> a, ReadOnlySpan<T> edges) where T : IFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(a);
        var counts = new long[Math.Max(edges.Length - 1, 0)];
        if (counts.Length > 0) Statistics.Histogram<T>(a.Contiguous(), Lane.Flat(a.Size), edges, counts, HistogramLastBin.ClosedInterval);
        return counts;
    }

    /// <summary>The covariance matrix of the rows of a matrix (one variable per row), with divisor <c>n − ddof</c>.</summary>
    public static NDArray<T> Covariance<T>(this NDArray<T> a, int ddof = 1) where T : IFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(a);
        if (a.Rank != 2) throw new ArgumentException("A covariance matrix is computed from a matrix.", nameof(a));
        int variables = a.Shape[0], observations = a.Shape[1];
        // NumPy takes the means along the observations of the array it was given: pairwise only when they are adjacent there.
        var means = observations <= 1 || a.Strides[1] == 1 ? SumMethod.Pairwise : SumMethod.SequentialFromFirst;
        var result = new T[checked(variables * variables)];
        Kernels.Products.Covariance<T>(a.Contiguous(), variables, observations, result, ddof, means);
        return NDArray<T>.Owning(result, [variables, variables]);
    }

    /// <summary>The correlation matrix of a covariance matrix.</summary>
    public static NDArray<T> Correlation<T>(this NDArray<T> covariance) where T : IFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(covariance);
        if (covariance.Rank != 2 || covariance.Shape[0] != covariance.Shape[1]) throw new ArgumentException("A covariance matrix is square.", nameof(covariance));
        var result = new T[covariance.Size];
        Kernels.Products.Correlation<T>(covariance.Contiguous(), covariance.Shape[0], result);
        return NDArray<T>.Owning(result, covariance.Shape.ToArray());
    }
}
