// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using MathemaSharp.Kernels;

namespace MathemaSharp.Arrays;

/// <summary>Reductions over all the elements or over chosen axes, and running totals. The loops are those of <c>MathemaSharp.Kernels</c>;
/// this class only brings the reduced axes together. NaN propagates unless said otherwise.
///
/// <para>Floating-point sums are added as NumPy adds them, so that the last bits do not depend on which face of the array is used: pairwise
/// when the reduced elements are adjacent in memory, one after the other from the first element otherwise.</para></summary>
public static class ArrayReductions
{
    delegate void Kernel<T, TResult>(ReadOnlySpan<T> source, Lane lane, Span<TResult> destination, SumMethod method, SumMethod deviations);

    /// <summary>Sum. <paramref name="method"/> overrides the choice described on the class.</summary>
    public static NDArray<T> Sum<T>(this NDArray<T> a, int[]? axes = null, bool keepDims = false, SumMethod? method = null, NanPolicy nan = NanPolicy.Propagate)
        where T : INumberBase<T>
        => Reduce<T, T>(a, axes, keepDims, (s, l, d, byLayout, _) =>
        {
            Kernels.Reductions.Sum<T>(s, l, d, nan, method ?? byLayout);
            PositiveZeros(d);
        });

    /// <summary>NumPy's sums start from +0, so the sum, mean or median of negative zeros is +0.</summary>
    internal static void PositiveZeros<T>(Span<T> values) where T : INumberBase<T>
    {
        for (int i = 0; i < values.Length; i++) values[i] += T.Zero;
    }

    public static NDArray<T> Product<T>(this NDArray<T> a, int[]? axes = null, bool keepDims = false, NanPolicy nan = NanPolicy.Propagate)
        where T : INumberBase<T>
        => Reduce<T, T>(a, axes, keepDims, (s, l, d, _, _) => Kernels.Reductions.Product<T>(s, l, d, nan));

    public static NDArray<T> Mean<T>(this NDArray<T> a, int[]? axes = null, bool keepDims = false, NanPolicy nan = NanPolicy.Propagate)
        where T : IFloatingPointIeee754<T>
        => Reduce<T, T>(a, axes, keepDims, (s, l, d, method, _) =>
        {
            Kernels.Reductions.Mean<T>(s, l, d, nan, method);
            PositiveZeros(d);
        });

    /// <summary>Variance with divisor <c>n − ddof</c>, in two passes. When the divisor is not positive the answer is NumPy's: +∞ for a
    /// positive sum of squares and NaN otherwise, or NaN when NaN values are omitted.</summary>
    public static NDArray<T> Variance<T>(this NDArray<T> a, int[]? axes = null, bool keepDims = false, int ddof = 0, NanPolicy nan = NanPolicy.Propagate)
        where T : IFloatingPointIeee754<T>
        => Reduce<T, T>(a, axes, keepDims, (s, l, d, method, deviations) =>
        {
            bool degenerate = nan == NanPolicy.Propagate && l.Length - ddof <= 0;
            Kernels.Reductions.Variance<T>(s, l, d, degenerate ? 0 : Math.Max(ddof, 0), nan, VarianceMethod.TwoPass, method, deviations);
            if (degenerate)
                for (int i = 0; i < d.Length; i++) d[i] = d[i] > T.Zero ? T.PositiveInfinity : T.NaN;
        });

    public static NDArray<T> Max<T>(this NDArray<T> a, int[]? axes = null, bool keepDims = false, NanPolicy nan = NanPolicy.Propagate)
        where T : INumber<T>
        => Reduce<T, T>(a, axes, keepDims, (s, l, d, _, _) => Kernels.Reductions.Max<T>(s, l, d, Span<int>.Empty, nan), needsElements: true);

    public static NDArray<T> Min<T>(this NDArray<T> a, int[]? axes = null, bool keepDims = false, NanPolicy nan = NanPolicy.Propagate)
        where T : INumber<T>
        => Reduce<T, T>(a, axes, keepDims, (s, l, d, _, _) => Kernels.Reductions.Min<T>(s, l, d, Span<int>.Empty, nan), needsElements: true);

    /// <summary>Whether any element is non-zero; NaN counts as non-zero.</summary>
    public static NDArray<bool> Any<T>(this NDArray<T> a, int[]? axes = null, bool keepDims = false) where T : INumberBase<T>
        => Reduce<T, bool>(a, axes, keepDims, (s, l, d, _, _) => Kernels.Reductions.Any<T>(s, l, d, true));

    public static NDArray<bool> All<T>(this NDArray<T> a, int[]? axes = null, bool keepDims = false) where T : INumberBase<T>
        => Reduce<T, bool>(a, axes, keepDims, (s, l, d, _, _) => Kernels.Reductions.All<T>(s, l, d, true));

    public static NDArray<long> CountNonZero<T>(this NDArray<T> a, int[]? axes = null, bool keepDims = false) where T : INumberBase<T>
        => Reduce<T, long>(a, axes, keepDims, (s, l, d, _, _) =>
        {
            var counts = new int[d.Length];
            Kernels.Reductions.CountNonZero<T>(s, l, counts, true);
            for (int i = 0; i < counts.Length; i++) d[i] = counts[i];
        });

    /// <summary>The position of the greatest element, counted in row-major order over the reduced axes.</summary>
    public static NDArray<long> ArgMax<T>(this NDArray<T> a, int[]? axes = null, bool keepDims = false, NanPolicy nan = NanPolicy.Propagate)
        where T : INumber<T>
        => Position(a, axes, keepDims, max: true, nan, out _);

    public static NDArray<long> ArgMin<T>(this NDArray<T> a, int[]? axes = null, bool keepDims = false, NanPolicy nan = NanPolicy.Propagate)
        where T : INumber<T>
        => Position(a, axes, keepDims, max: false, nan, out _);

    /// <summary>As the overload without it, also telling whether some of the chosen values is NaN: with NaN omitted, that means a slice
    /// held nothing else.</summary>
    public static NDArray<long> ArgMax<T>(this NDArray<T> a, int[]? axes, bool keepDims, NanPolicy nan, out bool choseNaN) where T : INumber<T>
        => Position(a, axes, keepDims, max: true, nan, out choseNaN);

    public static NDArray<long> ArgMin<T>(this NDArray<T> a, int[]? axes, bool keepDims, NanPolicy nan, out bool choseNaN) where T : INumber<T>
        => Position(a, axes, keepDims, max: false, nan, out choseNaN);

    static NDArray<long> Position<T>(NDArray<T> a, int[]? axes, bool keepDims, bool max, NanPolicy nan, out bool choseNaN) where T : INumber<T>
    {
        bool sawNaN = false;
        var result = Reduce<T, long>(a, axes, keepDims, (s, l, d, _, _) =>
        {
            var values = new T[d.Length];
            var indices = new int[d.Length];
            if (max) Kernels.Reductions.Max<T>(s, l, values, indices, nan);
            else Kernels.Reductions.Min<T>(s, l, values, indices, nan);
            for (int i = 0; i < indices.Length; i++) { d[i] = indices[i]; if (T.IsNaN(values[i])) sawNaN = true; }
        }, needsElements: true);
        choseNaN = sawNaN;
        return result;
    }

    /// <summary>The reverse of broadcasting: sums <paramref name="a"/> over the axes that were added or repeated to broadcast an array of
    /// <paramref name="shape"/> to its shape, and returns an array of that shape (the array itself when there is nothing to sum). This is
    /// what a gradient needs on its way back through a broadcast operation.</summary>
    public static NDArray<T> SumTo<T>(this NDArray<T> a, ReadOnlySpan<int> shape) where T : INumberBase<T>
    {
        ArgumentNullException.ThrowIfNull(a);
        if (a.Shape.SequenceEqual(shape)) return a;
        if (!ShapeOps.Broadcast(shape, a.Shape).AsSpan().SequenceEqual(a.Shape))
            throw new ArgumentException($"Shape {ShapeOps.Text(shape)} does not broadcast to {ShapeOps.Text(a.Shape)}.", nameof(shape));
        int lead = a.Rank - shape.Length;
        var axes = new List<int>(a.Rank);
        for (int axis = 0; axis < a.Rank; axis++)
            if (axis < lead || (shape[axis - lead] == 1 && a.Shape[axis] != 1)) axes.Add(axis);
        return a.Sum([.. axes], keepDims: true, method: SumMethod.Sequential).Reshape(shape);
    }

    /// <summary>Running sum along one axis, or along all the elements in row-major order when <paramref name="axis"/> is null.</summary>
    public static NDArray<T> CumulativeSum<T>(this NDArray<T> a, int? axis = null, NanPolicy nan = NanPolicy.Propagate) where T : INumber<T>
        => Scan(a, axis, ScanOp.Sum, nan);

    /// <summary>Running product, as <see cref="CumulativeSum{T}"/>.</summary>
    public static NDArray<T> CumulativeProduct<T>(this NDArray<T> a, int? axis = null, NanPolicy nan = NanPolicy.Propagate) where T : INumber<T>
        => Scan(a, axis, ScanOp.Product, nan);

    static NDArray<T> Scan<T>(NDArray<T> a, int? axis, ScanOp op, NanPolicy nan) where T : INumber<T>
    {
        ArgumentNullException.ThrowIfNull(a);
        int at = axis is { } chosen ? ShapeOps.NormalizeAxis(chosen, a.Rank) : -1;
        var result = new T[a.Size];
        if (a.Size > 0)
            Scans.Scan<T>(a.Contiguous(), at < 0 ? Lane.Flat(a.Size) : Lane.ForRowMajorAxis(a.Shape, at), result, op, ScanDirection.Forward, nan);
        return NDArray<T>.Owning(result, at < 0 ? [a.Size] : a.Shape.ToArray());
    }

    // No LINQ here: an interpreter reduces many tiny arrays, and the bookkeeping must not cost more than the loop.
    static NDArray<TResult> Reduce<T, TResult>(NDArray<T> a, int[]? axes, bool keepDims, Kernel<T, TResult> kernel, bool needsElements = false)
    {
        ArgumentNullException.ThrowIfNull(a);
        int rank = a.Rank;
        Span<bool> reduced = rank <= 32 ? stackalloc bool[rank] : new bool[rank];
        ReducedAxes(a.Shape, axes, reduced, out int length, out int count);
        var outShape = ResultShape(a.Shape, reduced, keepDims);
        if (needsElements && length == 0 && count > 0) throw NoElements();
        var result = new TResult[count];
        if (count > 0)
        {
            var source = Lanes(a, reduced, out var lane, out var method, out var deviations);
            kernel(source, lane, result, method, deviations);
        }
        return NDArray<TResult>.Owning(result, outShape);
    }

    /// <summary>Marks the axes of <paramref name="axes"/> (all of them when null) and gives the number of elements of each lane and of
    /// lanes.</summary>
    internal static void ReducedAxes(ReadOnlySpan<int> shape, int[]? axes, Span<bool> reduced, out int length, out int count)
    {
        if (axes is null) reduced.Fill(true);
        else
        {
            reduced.Clear();
            foreach (var axis in axes)
            {
                int at = ShapeOps.NormalizeAxis(axis, shape.Length);
                if (reduced[at]) throw new ArgumentException("An axis is repeated.", nameof(axes));
                reduced[at] = true;
            }
        }
        length = 1;
        count = 1;
        for (int i = 0; i < shape.Length; i++)
            if (reduced[i]) length = checked(length * shape[i]);
            else count = checked(count * shape[i]);
    }

    internal static int[] ResultShape(ReadOnlySpan<int> shape, ReadOnlySpan<bool> reduced, bool keepDims)
    {
        int gone = 0;
        foreach (var r in reduced) if (r) gone++;
        var result = new int[keepDims ? shape.Length : shape.Length - gone];
        for (int i = 0, o = 0; i < shape.Length; i++)
            if (!reduced[i]) result[o++] = shape[i];
            else if (keepDims) result[o++] = 1;
        return result;
    }

    /// <summary>The elements of <paramref name="a"/> arranged in lanes of the reduced axes, and how to add them up. A contiguous array
    /// whose reduced axes are adjacent is read where it is; any other is copied with the reduced axes last.</summary>
    internal static ReadOnlySpan<T> Lanes<T>(NDArray<T> a, ReadOnlySpan<bool> reduced, out Lane lane, out SumMethod method, out SumMethod deviations)
    {
        var shape = a.Shape;
        int rank = shape.Length, first = rank, last = -1, gone = 0, length = 1, count = 1;
        for (int i = 0; i < rank; i++)
            if (reduced[i])
            {
                gone++;
                length *= shape[i];
                first = Math.Min(first, i);
                last = i;
            }
            else count *= shape[i];
        bool adjacent = gone == 0 || last - first == gone - 1;

        if (adjacent && a.IsContiguous)
        {
            // Without reduced axes every element is a lane of its own.
            int inner = 1, outer = 1;
            for (int i = gone == 0 ? rank : last + 1; i < rank; i++) inner *= shape[i];
            for (int i = 0; i < (gone == 0 ? rank : first); i++) outer *= shape[i];
            lane = new Lane(length, inner, outer);
            method = deviations = SumMethod.Pairwise;   // the kernel adds pairwise when the elements of a lane are adjacent, as NumPy does
            return a.AsSpan();
        }

        var order = new int[rank];
        Span<int> sizes = rank <= 32 ? stackalloc int[gone] : new int[gone], steps = rank <= 32 ? stackalloc int[gone] : new int[gone];
        for (int i = 0, keep = 0, drop = 0; i < rank; i++)
            if (reduced[i])
            {
                sizes[drop] = shape[i];
                steps[drop] = a.Strides[i];
                order[rank - gone + drop++] = i;
            }
            else order[keep++] = i;
        lane = new Lane(length, 1, count);
        // NumPy adds pairwise only when the reduced axes form one run of adjacent elements in the array as it is, not in the copy.
        bool pairwise = false;
        if (gone > 0 && length > 0)
        {
            var walker = new Walker(sizes, steps);
            pairwise = walker.Length == length && walker.Stride0 == 1;
        }
        method = pairwise ? SumMethod.Pairwise : SumMethod.SequentialFromFirst;
        // The squared deviations of a variance are a new contiguous array of the original shape.
        bool trailing = gone == 0;
        if (gone > 0 && adjacent)
        {
            int after = 1;
            for (int i = last + 1; i < rank; i++) after *= shape[i];
            trailing = after == 1;
        }
        deviations = trailing ? SumMethod.Pairwise : SumMethod.SequentialFromFirst;
        return a.Transpose(order).Contiguous();
    }

    static ArgumentException NoElements() => new("A reduction without an identity needs at least one element.");
}
