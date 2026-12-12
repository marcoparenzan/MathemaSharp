// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using System.Runtime.InteropServices;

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

    public Table(T[,] x)
    {
        Rows = x.GetLength(0);
        Features = x.GetLength(1);
        Columns = new T[Features][];
        Present = new int[Features][];
        Missing = new int[Features][];
        for (int f = 0; f < Features; f++)
        {
            var c = Columns[f] = new T[Rows];
            for (int i = 0; i < Rows; i++) c[i] = x[i, f];
            var present = Enumerable.Range(0, Rows).Where(i => !T.IsNaN(c[i])).ToArray();
            Array.Sort(present, (a, b) => { int o = c[a].CompareTo(c[b]); return o != 0 ? o : a.CompareTo(b); });
            Present[f] = present;
            Missing[f] = Enumerable.Range(0, Rows).Where(i => T.IsNaN(c[i])).ToArray();
        }
    }
}

internal static class Table
{
    public static void Check<T>(T[,] x, ReadOnlySpan<T> y) where T : IFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(x);
        if (x.GetLength(0) == 0 || x.GetLength(1) == 0) throw new ArgumentException("At least one row and one feature are required.", nameof(x));
        if (y.Length != x.GetLength(0)) throw new ArgumentException("One target per row is required.", nameof(y));
        foreach (T v in x) if (T.IsInfinity(v)) throw new ArgumentException("Infinite features are not allowed (NaN means missing).", nameof(x));
        foreach (T v in y) if (!T.IsFinite(v)) throw new ArgumentException("The targets must be finite.", nameof(y));
    }

    public static ReadOnlySpan<T> Row<T>(T[,] x, int i)
    {
        int columns = x.GetLength(1);
        return columns == 0 ? default : MemoryMarshal.CreateReadOnlySpan(ref x[i, 0], columns);
    }

    public static T[] PredictRows<T>(T[,] x, int features, RowFunction<T> predict)
    {
        ArgumentNullException.ThrowIfNull(x);
        if (x.GetLength(1) != features) throw new ArgumentException("The table must have one column per feature.", nameof(x));
        var result = new T[x.GetLength(0)];
        for (int i = 0; i < result.Length; i++) result[i] = predict(Row(x, i));
        return result;
    }
}
