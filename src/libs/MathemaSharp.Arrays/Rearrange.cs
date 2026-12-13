// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
namespace MathemaSharp.Arrays;

/// <summary>What a padded position holds, outside a constant.</summary>
public enum PadMode
{
    /// <summary>The nearest element: <c>a a | a b c | c c</c>.</summary>
    Edge,
    /// <summary>Mirrored about the edge element: <c>c b | a b c | b a</c>.</summary>
    Reflect,
    /// <summary>Mirrored about the edge, repeating it: <c>b a | a b c | c b</c>.</summary>
    Symmetric,
    /// <summary>Periodic: <c>b c | a b c | a b</c>.</summary>
    Wrap,
}

/// <summary>Arrays made by moving or repeating elements. The results are new row-major arrays.</summary>
public static class Rearrange
{
    /// <summary>The positions <paramref name="positions"/> of one axis, in that order; a position may appear more than once.</summary>
    public static NDArray<T> TakeAlong<T>(this NDArray<T> a, int axis, ReadOnlySpan<int> positions)
    {
        ArgumentNullException.ThrowIfNull(a);
        int at = ShapeOps.NormalizeAxis(axis, a.Rank), length = a.Shape[at];
        foreach (int position in positions)
            if ((uint)position >= (uint)length) throw new ArgumentOutOfRangeException(nameof(positions), $"Position {position} is outside axis {at} of length {length}.");
        var shape = a.Shape.ToArray();
        shape[at] = positions.Length;
        var result = new T[ShapeOps.SizeOf(shape)];
        if (result.Length > 0)
        {
            var source = a.Contiguous();
            int outer = ShapeOps.SizeOf(shape.AsSpan(0, at)), block = ShapeOps.SizeOf(shape.AsSpan(at + 1));
            for (int i = 0, written = 0; i < outer; i++)
                foreach (int position in positions)
                {
                    source.Slice((i * length + position) * block, block).CopyTo(result.AsSpan(written, block));
                    written += block;
                }
        }
        return NDArray<T>.Owning(result, shape);
    }

    /// <summary>Elements moved <paramref name="shift"/> positions along an axis, those leaving one end entering at the other. Without an
    /// axis the elements are moved in row-major order and the shape is kept.</summary>
    public static NDArray<T> Roll<T>(this NDArray<T> a, int shift, int? axis = null)
    {
        ArgumentNullException.ThrowIfNull(a);
        if (axis is null)
        {
            if (a.Size == 0) return a.Copy();
            var line = NDArray<T>.Owning(a.ToArray(), [a.Size]).Roll(shift, 0);
            return NDArray<T>.Owning(line.Buffer, a.Shape.ToArray());
        }
        int at = ShapeOps.NormalizeAxis(axis.Value, a.Rank), length = a.Shape[at];
        var result = NDArray<T>.Owning(new T[a.Size], a.Shape.ToArray());
        if (length == 0) return result;
        int moved = ((shift % length) + length) % length;
        result.Narrow(at, moved, length - moved).CopyFrom(a.Narrow(at, 0, length - moved));
        result.Narrow(at, 0, moved).CopyFrom(a.Narrow(at, length - moved, moved));
        return result;
    }

    /// <summary>The array repeated <paramref name="repetitions"/> times along each axis; the shorter of the two is extended with ones on the left.</summary>
    public static NDArray<T> Tile<T>(this NDArray<T> a, params ReadOnlySpan<int> repetitions)
    {
        ArgumentNullException.ThrowIfNull(a);
        int rank = Math.Max(a.Rank, repetitions.Length);
        // Every axis becomes two: how many copies (of length one in the source), then the axis itself.
        var spread = new int[rank * 2];
        var single = new int[rank * 2];
        var steps = new int[rank * 2];
        var shape = new int[rank];
        for (int i = 0; i < rank; i++)
        {
            int own = i - (rank - a.Rank), copy = i - (rank - repetitions.Length);
            int length = own < 0 ? 1 : a.Shape[own], times = copy < 0 ? 1 : repetitions[copy];
            ArgumentOutOfRangeException.ThrowIfNegative(times, nameof(repetitions));
            (spread[2 * i], spread[2 * i + 1]) = (times, length);
            (single[2 * i], single[2 * i + 1]) = (1, length);
            steps[2 * i + 1] = own < 0 ? 0 : a.Strides[own];
            shape[i] = checked(times * length);
        }
        var view = new NDArray<T>(a.Buffer, single, steps, a.Offset).BroadcastTo(spread);
        return NDArray<T>.Owning(view.ToArray(), shape);
    }

    /// <summary>Every element repeated <paramref name="times"/> times along an axis; without an axis, along the elements in row-major order.</summary>
    public static NDArray<T> Repeat<T>(this NDArray<T> a, int times, int? axis = null)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentOutOfRangeException.ThrowIfNegative(times);
        if (axis is null) return NDArray<T>.Owning(a.ToArray(), [a.Size]).Repeat(times, 0);
        int at = ShapeOps.NormalizeAxis(axis.Value, a.Rank);
        var repeated = a.ExpandDims(at + 1);
        var spread = repeated.Shape.ToArray();
        spread[at + 1] = times;
        var shape = a.Shape.ToArray();
        shape[at] = checked(shape[at] * times);
        return NDArray<T>.Owning(repeated.BroadcastTo(spread).ToArray(), shape);
    }

    /// <summary>The array extended on both ends of every axis with elements of its own, chosen by <paramref name="mode"/>. Pads longer
    /// than the array repeat the pattern.</summary>
    public static NDArray<T> Pad<T>(this NDArray<T> a, ReadOnlySpan<(int Before, int After)> widths, PadMode mode)
    {
        ArgumentNullException.ThrowIfNull(a);
        if (widths.Length != a.Rank) throw new ArgumentException("One pair of widths per axis is needed.", nameof(widths));
        var result = a;
        for (int axis = 0; axis < a.Rank; axis++)
        {
            var (before, after) = widths[axis];
            ArgumentOutOfRangeException.ThrowIfNegative(before, nameof(widths));
            ArgumentOutOfRangeException.ThrowIfNegative(after, nameof(widths));
            if (before == 0 && after == 0) continue;
            int length = a.Shape[axis];
            if (length == 0) throw new ArgumentException($"Axis {axis} is empty: it can only be padded with a constant.", nameof(a));
            var positions = new int[length + before + after];
            for (int j = 0; j < positions.Length; j++) positions[j] = Source(j - before, length, mode);
            result = result.TakeAlong(axis, positions);
        }
        return ReferenceEquals(result, a) ? a.Copy() : result;
    }

    /// <summary>The array extended on both ends of every axis with <paramref name="value"/>.</summary>
    public static NDArray<T> Pad<T>(this NDArray<T> a, ReadOnlySpan<(int Before, int After)> widths, T value)
    {
        ArgumentNullException.ThrowIfNull(a);
        if (widths.Length != a.Rank) throw new ArgumentException("One pair of widths per axis is needed.", nameof(widths));
        var shape = new int[a.Rank];
        for (int i = 0; i < a.Rank; i++)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(widths[i].Before, nameof(widths));
            ArgumentOutOfRangeException.ThrowIfNegative(widths[i].After, nameof(widths));
            shape[i] = checked(a.Shape[i] + widths[i].Before + widths[i].After);
        }
        var values = new T[ShapeOps.SizeOf(shape)];
        Array.Fill(values, value);
        var result = NDArray<T>.Owning(values, shape);
        var inner = result;
        for (int i = 0; i < a.Rank; i++) inner = inner.Narrow(i, widths[i].Before, a.Shape[i]);
        inner.CopyFrom(a);
        return result;
    }

    static int Source(int position, int length, PadMode mode)
    {
        static int Modulo(int value, int period) => ((value % period) + period) % period;
        switch (mode)
        {
            case PadMode.Edge: return Math.Clamp(position, 0, length - 1);
            case PadMode.Wrap: return Modulo(position, length);
            case PadMode.Symmetric:
                int mirrored = Modulo(position, 2 * length);
                return mirrored < length ? mirrored : 2 * length - 1 - mirrored;
            case PadMode.Reflect:
                if (length == 1) return 0;
                int reflected = Modulo(position, 2 * (length - 1));
                return reflected < length ? reflected : 2 * (length - 1) - reflected;
            default: throw new ArgumentOutOfRangeException(nameof(mode));
        }
    }
}
