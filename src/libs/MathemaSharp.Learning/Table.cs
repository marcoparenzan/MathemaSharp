// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using MathemaSharp.Arrays;

namespace MathemaSharp.Learning;

internal delegate T RowFunction<T>(ReadOnlySpan<T> row);

/// <summary>The training features by column, with the row order that sorts each column (missing rows apart). Sorted once for all the trees.</summary>
internal sealed class Table<T> where T : IFloatingPointIeee754<T>
{
    public readonly int Rows, Features;
    public readonly T[][] Columns;
    /// <summary>For each feature, the rows with a value in ascending order of value, ties by row number.</summary>
    public readonly int[][] Present;
    /// <summary>For each feature, the rows with NaN in row order.</summary>
    public readonly int[][] Missing;

    public Table(NDArray<T> x)
    {
        Rows = x.Shape[0];
        Features = x.Shape[1];
        Columns = new T[Features][];
        Present = new int[Features][];
        Missing = new int[Features][];
        for (int f = 0; f < Features; f++)
        {
            var c = Columns[f] = new T[Rows];
            var values = x.Contiguous();
            for (int i = 0; i < Rows; i++) c[i] = values[i * Features + f];
            var present = Enumerable.Range(0, Rows).Where(i => !T.IsNaN(c[i])).ToArray();
            Array.Sort(present, (a, b) => { int o = c[a].CompareTo(c[b]); return o != 0 ? o : a.CompareTo(b); });
            Present[f] = present;
            Missing[f] = Enumerable.Range(0, Rows).Where(i => T.IsNaN(c[i])).ToArray();
        }
    }
}

internal static class Table
{
    /// <summary>A table as one row-major run of its buffer, so that a row is a span: the array itself when it already is, a copy otherwise.</summary>
    public static NDArray<T> Rows<T>(NDArray<T> x)
    {
        ArgumentNullException.ThrowIfNull(x);
        if (x.Rank != 2) throw new ArgumentException("A table [rows, features] is required.", nameof(x));
        return x.IsContiguous ? x : x.Copy();
    }

    public static void Check<T>(NDArray<T> x, ReadOnlySpan<T> y) where T : IFloatingPointIeee754<T>
    {
        if (x.Shape[0] == 0 || x.Shape[1] == 0) throw new ArgumentException("At least one row and one feature are required.", nameof(x));
        if (y.Length != x.Shape[0]) throw new ArgumentException("One target per row is required.", nameof(y));
        foreach (T v in x.Contiguous()) if (T.IsInfinity(v)) throw new ArgumentException("Infinite features are not allowed (NaN means missing).", nameof(x));
        foreach (T v in y) if (!T.IsFinite(v)) throw new ArgumentException("The targets must be finite.", nameof(y));
    }

    /// <summary>One row of a table returned by <see cref="Rows{T}"/>.</summary>
    public static ReadOnlySpan<T> Row<T>(NDArray<T> x, int i) => x.Contiguous().Slice(i * x.Shape[1], x.Shape[1]);

    public static T[] PredictRows<T>(NDArray<T> x, int features, RowFunction<T> predict)
    {
        x = Rows(x);
        if (x.Shape[1] != features) throw new ArgumentException("The table must have one column per feature.", nameof(x));
        var result = new T[x.Shape[0]];
        for (int i = 0; i < result.Length; i++) result[i] = predict(Row(x, i));
        return result;
    }
}
