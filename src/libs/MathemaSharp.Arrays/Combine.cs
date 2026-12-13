// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;

namespace MathemaSharp.Arrays;

/// <summary>Joining arrays. The results are new arrays.</summary>
public static class Combine
{
    /// <summary>The identity matrix of order <paramref name="n"/>.</summary>
    public static NDArray<T> Identity<T>(int n) where T : INumberBase<T>
    {
        ArgumentOutOfRangeException.ThrowIfNegative(n);
        var values = new T[checked(n * n)];
        Array.Fill(values, T.Zero);
        for (int i = 0; i < n; i++) values[i * n + i] = T.One;
        return NDArray<T>.Owning(values, [n, n]);
    }

    public static NDArray<T> Concatenate<T>(IReadOnlyList<NDArray<T>> arrays, int axis = 0)
    {
        ArgumentNullException.ThrowIfNull(arrays);
        if (arrays.Count == 0) throw new ArgumentException("Nothing to concatenate.", nameof(arrays));
        int rank = arrays[0].Rank, at = ShapeOps.NormalizeAxis(axis, rank);
        var shape = arrays[0].Shape.ToArray();
        for (int i = 1; i < arrays.Count; i++)
        {
            var other = arrays[i];
            if (other.Rank != rank) throw new ArgumentException("The arrays differ in rank.", nameof(arrays));
            for (int d = 0; d < rank; d++)
                if (d != at && other.Shape[d] != arrays[0].Shape[d]) throw new ArgumentException($"The arrays differ along axis {d}.", nameof(arrays));
            shape[at] = checked(shape[at] + other.Shape[at]);
        }
        var result = new T[ShapeOps.SizeOf(shape)];
        if (result.Length > 0)
        {
            int outer = ShapeOps.SizeOf(shape.AsSpan(0, at));
            var parts = arrays.Select(a => a.ToArray()).ToArray();
            for (int i = 0, written = 0; i < outer; i++)
                foreach (var part in parts)
                {
                    int block = part.Length / outer;
                    Array.Copy(part, i * block, result, written, block);
                    written += block;
                }
        }
        return NDArray<T>.Owning(result, shape);
    }

    /// <summary>Joins arrays of one shape along a new axis.</summary>
    public static NDArray<T> Stack<T>(IReadOnlyList<NDArray<T>> arrays, int axis = 0)
    {
        ArgumentNullException.ThrowIfNull(arrays);
        if (arrays.Count == 0) throw new ArgumentException("Nothing to stack.", nameof(arrays));
        foreach (var a in arrays)
            if (!a.Shape.SequenceEqual(arrays[0].Shape)) throw new ArgumentException("The arrays differ in shape.", nameof(arrays));
        return Concatenate(arrays.Select(a => a.ExpandDims(axis)).ToList(), axis);
    }
}
