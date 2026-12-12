// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
namespace MathemaSharp.Arrays;

/// <summary>Arithmetic on shapes and strides, without elements.</summary>
public static class ShapeOps
{
    /// <summary>Number of elements of a shape.</summary>
    public static int SizeOf(ReadOnlySpan<int> shape)
    {
        bool empty = false;
        foreach (var length in shape)
        {
            if (length < 0) throw new ArgumentOutOfRangeException(nameof(shape), "Axis lengths cannot be negative.");
            empty |= length == 0;
        }
        if (empty) return 0;
        long size = 1;
        foreach (var length in shape)
        {
            size *= length;
            if (size > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(shape), "The array is too big.");
        }
        return (int)size;
    }

    /// <summary>Row-major strides of a new array.</summary>
    public static int[] ContiguousStrides(ReadOnlySpan<int> shape)
    {
        var strides = new int[shape.Length];
        int next = 1;
        for (int axis = shape.Length - 1; axis >= 0; axis--)
        {
            strides[axis] = next;
            next *= Math.Max(shape[axis], 1);
        }
        return strides;
    }

    /// <summary>The shape two shapes broadcast to: aligned from the last axis, lengths equal or one.</summary>
    public static int[] Broadcast(ReadOnlySpan<int> left, ReadOnlySpan<int> right)
    {
        var result = new int[Math.Max(left.Length, right.Length)];
        for (int axis = 0; axis < result.Length; axis++)
        {
            int l = axis - (result.Length - left.Length), r = axis - (result.Length - right.Length);
            int a = l < 0 ? 1 : left[l], b = r < 0 ? 1 : right[r];
            if (a != b && a != 1 && b != 1) throw new ArgumentException($"Shapes {Text(left)} and {Text(right)} cannot be broadcast together.");
            result[axis] = a == 1 ? b : a;
        }
        return result;
    }

    /// <summary>Strides that repeat an array of <paramref name="shape"/> over the larger shape <paramref name="target"/>.</summary>
    public static int[] BroadcastStrides(ReadOnlySpan<int> shape, ReadOnlySpan<int> strides, ReadOnlySpan<int> target)
    {
        if (target.Length < shape.Length) throw new ArgumentException($"Shape {Text(shape)} cannot be broadcast to {Text(target)}.");
        var result = new int[target.Length];
        int lead = target.Length - shape.Length;
        for (int axis = 0; axis < shape.Length; axis++)
        {
            if (shape[axis] == target[axis + lead]) result[axis + lead] = strides[axis];
            else if (shape[axis] != 1) throw new ArgumentException($"Shape {Text(shape)} cannot be broadcast to {Text(target)}.");
        }
        return result;
    }

    /// <summary>A negative axis counts from the end; the result is in <c>0 … rank−1</c>.</summary>
    public static int NormalizeAxis(int axis, int rank)
    {
        if (axis < -rank || axis >= rank) throw new ArgumentOutOfRangeException(nameof(axis), $"Axis {axis} does not exist in an array of rank {rank}.");
        return axis < 0 ? axis + rank : axis;
    }

    public static string Text(ReadOnlySpan<int> shape) => "(" + string.Join(", ", shape.ToArray()) + (shape.Length == 1 ? ",)" : ")");

    /// <summary>Strides that give <paramref name="newShape"/> over the same elements in the same order, when a view can express them.</summary>
    internal static bool TryReshape(ReadOnlySpan<int> shape, ReadOnlySpan<int> strides, ReadOnlySpan<int> newShape, out int[] newStrides)
    {
        newStrides = new int[newShape.Length];
        if (SizeOf(newShape) == 0) { newStrides = ContiguousStrides(newShape); return true; }
        Span<int> old = stackalloc int[shape.Length], step = stackalloc int[shape.Length];
        int count = 0;
        for (int axis = 0; axis < shape.Length; axis++)
            if (shape[axis] != 1) { old[count] = shape[axis]; step[count++] = strides[axis]; }
        int oi = 0, oj = 1, ni = 0, nj = 1;
        while (ni < newShape.Length && oi < count)
        {
            long product = newShape[ni], source = old[oi];
            while (product != source)
                if (product < source) product *= newShape[nj++]; else source *= old[oj++];
            for (int k = oi; k < oj - 1; k++)
                if (step[k] != old[k + 1] * step[k + 1]) return false;
            newStrides[nj - 1] = step[oj - 1];
            for (int k = nj - 1; k > ni; k--) newStrides[k - 1] = newStrides[k] * newShape[k];
            ni = nj++;
            oi = oj++;
        }
        int last = ni >= 1 ? newStrides[ni - 1] : 1;
        for (int k = ni; k < newShape.Length; k++) newStrides[k] = last;
        return true;
    }
}
