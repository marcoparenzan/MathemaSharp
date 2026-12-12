// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using MathemaSharp.Kernels;

namespace MathemaSharp.Arrays;

/// <summary>Reductions over all the elements or over chosen axes, and running totals. The loops are those of <c>MathemaSharp.Kernels</c>;
/// this class only brings the reduced axes together. NaN propagates unless said otherwise.</summary>
public static class ArrayReductions
{
    delegate void Kernel<T>(ReadOnlySpan<T> source, Lane lane, Span<T> destination);

    /// <summary>Sum; pairwise by default, as NumPy does along adjacent elements.</summary>
    public static NDArray<T> Sum<T>(this NDArray<T> a, int[]? axes = null, bool keepDims = false, SumMethod method = SumMethod.Pairwise, NanPolicy nan = NanPolicy.Propagate)
        where T : INumberBase<T>
        => Reduce<T>(a, axes, keepDims, (s, l, d) => Kernels.Reductions.Sum<T>(s, l, d, nan, method));

    public static NDArray<T> Product<T>(this NDArray<T> a, int[]? axes = null, bool keepDims = false, NanPolicy nan = NanPolicy.Propagate)
        where T : INumberBase<T>
        => Reduce<T>(a, axes, keepDims, (s, l, d) => Kernels.Reductions.Product<T>(s, l, d, nan));

    public static NDArray<T> Mean<T>(this NDArray<T> a, int[]? axes = null, bool keepDims = false, NanPolicy nan = NanPolicy.Propagate)
        where T : IFloatingPointIeee754<T>
        => Reduce<T>(a, axes, keepDims, (s, l, d) => Kernels.Reductions.Mean<T>(s, l, d, nan, SumMethod.Pairwise));

    /// <summary>Variance with divisor <c>n − ddof</c>, in two passes.</summary>
    public static NDArray<T> Variance<T>(this NDArray<T> a, int[]? axes = null, bool keepDims = false, int ddof = 0, NanPolicy nan = NanPolicy.Propagate)
        where T : IFloatingPointIeee754<T>
        => Reduce<T>(a, axes, keepDims, (s, l, d) => Kernels.Reductions.Variance<T>(s, l, d, ddof, nan, VarianceMethod.TwoPass));

    public static NDArray<T> Max<T>(this NDArray<T> a, int[]? axes = null, bool keepDims = false, NanPolicy nan = NanPolicy.Propagate)
        where T : INumber<T>
        => Reduce<T>(a, axes, keepDims, (s, l, d) => Kernels.Reductions.Max<T>(s, l, d, new int[l.Count], nan), needsElements: true);

    public static NDArray<T> Min<T>(this NDArray<T> a, int[]? axes = null, bool keepDims = false, NanPolicy nan = NanPolicy.Propagate)
        where T : INumber<T>
        => Reduce<T>(a, axes, keepDims, (s, l, d) => Kernels.Reductions.Min<T>(s, l, d, new int[l.Count], nan), needsElements: true);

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

    /// <summary>Running sum along one axis.</summary>
    public static NDArray<T> CumulativeSum<T>(this NDArray<T> a, int axis) where T : INumber<T> => Scan(a, axis, ScanOp.Sum);

    /// <summary>Running product along one axis.</summary>
    public static NDArray<T> CumulativeProduct<T>(this NDArray<T> a, int axis) where T : INumber<T> => Scan(a, axis, ScanOp.Product);

    static NDArray<T> Scan<T>(NDArray<T> a, int axis, ScanOp op) where T : INumber<T>
    {
        ArgumentNullException.ThrowIfNull(a);
        int at = ShapeOps.NormalizeAxis(axis, a.Rank);
        var result = new T[a.Size];
        if (a.Size > 0) Scans.Scan<T>(a.Contiguous(), Lane.ForRowMajorAxis(a.Shape, at), result, op);
        return NDArray<T>.Owning(result, a.Shape.ToArray());
    }

    // No LINQ here: an interpreter reduces many tiny arrays, and the bookkeeping must not cost more than the loop.
    static NDArray<T> Reduce<T>(NDArray<T> a, int[]? axes, bool keepDims, Kernel<T> kernel, bool needsElements = false)
    {
        ArgumentNullException.ThrowIfNull(a);
        int rank = a.Rank;
        var shape = a.Shape;
        if (axes is null)
        {
            if (needsElements && a.Size == 0) throw NoElements();
            var total = new T[1];
            kernel(a.Contiguous(), Lane.Flat(a.Size), total);
            var ones = keepDims ? new int[rank] : [];
            Array.Fill(ones, 1);
            return NDArray<T>.Owning(total, ones);
        }

        Span<bool> reduced = rank <= 32 ? stackalloc bool[rank] : new bool[rank];
        reduced.Clear();
        foreach (var axis in axes)
        {
            int at = ShapeOps.NormalizeAxis(axis, rank);
            if (reduced[at]) throw new ArgumentException("An axis is repeated.", nameof(axes));
            reduced[at] = true;
        }

        int length = 1, count = 1, gone = axes.Length, first = rank, last = -1;
        var outShape = new int[keepDims ? rank : rank - gone];
        for (int i = 0, o = 0; i < rank; i++)
        {
            if (reduced[i])
            {
                length = checked(length * shape[i]);
                first = Math.Min(first, i);
                last = i;
                if (keepDims) outShape[o++] = 1;
            }
            else
            {
                count = checked(count * shape[i]);
                outShape[o++] = shape[i];
            }
        }
        if (needsElements && length == 0 && count > 0) throw NoElements();

        var result = new T[count];
        if (count > 0)
        {
            // Adjacent reduced axes of a contiguous array are one lane in place; otherwise they are moved to the end and copied.
            if ((gone == 0 || last - first == gone - 1) && a.IsContiguous)
            {
                int inner = 1;
                for (int i = gone == 0 ? rank : last + 1; i < rank; i++) inner *= shape[i];
                kernel(a.AsSpan(), new Lane(length, inner, count / inner), result);
            }
            else
            {
                var order = new int[rank];
                for (int i = 0, keep = 0, drop = rank - gone; i < rank; i++) order[reduced[i] ? drop++ : keep++] = i;
                kernel(a.Transpose(order).Contiguous(), new Lane(length, 1, count), result);
            }
        }
        return NDArray<T>.Owning(result, outShape);
    }

    static ArgumentException NoElements() => new("A reduction without an identity needs at least one element.");
}
