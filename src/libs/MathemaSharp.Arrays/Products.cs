// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;

namespace MathemaSharp.Arrays;

/// <summary>Matrix products, with the shape rules of NumPy's <c>matmul</c>. The arithmetic is that of <c>MathemaSharp.Kernels.Products</c>.</summary>
public static class ArrayProducts
{
    const long ParallelThreshold = 1 << 19;

    /// <summary>Product of the last two axes; a one-dimensional operand is a row on the left and a column on the right, and that axis is
    /// dropped from the result; the leading axes broadcast.</summary>
    public static NDArray<T> MatMul<T>(this NDArray<T> a, NDArray<T> b) where T : INumberBase<T>
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        if (a.Rank == 0 || b.Rank == 0) throw new ArgumentException("A matrix product needs at least one axis on each side.");
        bool row = a.Rank == 1, column = b.Rank == 1;
        var left = row ? a.ExpandDims(0) : a;
        var right = column ? b.ExpandDims(1) : b;
        int m = left.Shape[^2], k = left.Shape[^1], n = right.Shape[^1];
        if (right.Shape[^2] != k) throw new ArgumentException($"Inner dimensions differ: {ShapeOps.Text(a.Shape)} times {ShapeOps.Text(b.Shape)}.", nameof(b));
        var batch = ShapeOps.Broadcast(left.Shape[..^2], right.Shape[..^2]);
        int batches = ShapeOps.SizeOf(batch), size = checked(m * n);
        var result = new T[checked(batches * size)];
        if (result.Length > 0 && k > 0)
        {
            var (x, xStep) = Stacked(left, batch, m, k);
            var (y, yStep) = Stacked(right, batch, k, n);
            // One matrix on the right for every batch on the left: one product over all the rows. Each row is computed exactly as before,
            // and a large total can then be shared among threads.
            if (yStep == 0 && xStep != 0) { m = checked(m * batches); batches = 1; size = result.Length; }
            if (batches == 1 && (long)m * k * n >= ParallelThreshold)
                Kernels.Products.MatMulParallel(x, y, result, m, k, n);
            else
                for (int i = 0; i < batches; i++)
                    Kernels.Products.MatMul<T>(x.AsSpan(i * xStep, m * k), y.AsSpan(i * yStep, k * n), result.AsSpan(i * size, size), m, k, n);
        }
        var shape = new List<int>(batch);
        if (!row) shape.Add(left.Shape[^2]);
        if (!column) shape.Add(n);
        return NDArray<T>.Owning(result, [.. shape]);
    }

    // The matrices of an operand one after the other; one matrix shared by all the batches is not repeated.
    static (T[] Values, int Step) Stacked<T>(NDArray<T> a, int[] batch, int rows, int columns)
        => ShapeOps.SizeOf(a.Shape[..^2]) == 1
            ? (Whole(a), 0)
            : (Whole(a.BroadcastTo([.. batch, rows, columns])), rows * columns);

    static T[] Whole<T>(NDArray<T> a) => a.IsContiguous && a.Offset == 0 && a.Size == a.Buffer.Length ? a.Buffer : a.ToArray();
}
