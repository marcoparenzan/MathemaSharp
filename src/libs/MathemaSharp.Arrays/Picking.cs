// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
namespace MathemaSharp.Arrays;

/// <summary>Elements picked one by one: the positions of the true elements of a mask, and copies from and to listed positions of a
/// buffer. This is what indexing with arrays and masks is made of.</summary>
public static class Picking
{
    /// <summary>The buffer positions of the elements of a view, in row-major order.</summary>
    public static int[] Positions(ReadOnlySpan<int> shape, ReadOnlySpan<int> strides, int offset = 0)
    {
        var result = new int[ShapeOps.SizeOf(shape)];
        if (result.Length == 0) return result;
        var walker = new Walker(shape, strides);
        int written = 0;
        do
        {
            for (int i = 0, position = offset + walker.Offset0; i < walker.Length; i++, position += walker.Stride0) result[written++] = position;
        }
        while (walker.Next());
        return result;
    }

    /// <summary>A new array of the given shape with the element of <paramref name="source"/>'s buffer at each of the positions, which are
    /// absolute: they do not count from the view's offset.</summary>
    public static NDArray<T> Gather<T>(this NDArray<T> source, ReadOnlySpan<int> positions, ReadOnlySpan<int> shape)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (ShapeOps.SizeOf(shape) != positions.Length) throw new ArgumentException("Shape and number of positions differ.", nameof(shape));
        var buffer = source.Buffer;
        var result = new T[positions.Length];
        for (int i = 0; i < positions.Length; i++) result[i] = buffer[positions[i]];
        return NDArray<T>.Owning(result, shape.ToArray());
    }

    /// <summary>Writes the elements of <paramref name="values"/>, in row-major order, at the positions of <paramref name="target"/>'s
    /// buffer. A repeated position keeps the last value.</summary>
    public static void Scatter<T>(this NDArray<T> target, ReadOnlySpan<int> positions, NDArray<T> values)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(values);
        if (values.Size != positions.Length) throw new ArgumentException("Values and positions differ in number.", nameof(values));
        var source = ReferenceEquals(target.Buffer, values.Buffer) ? values.ToArray() : values.Contiguous();
        var buffer = target.Buffer;
        for (int i = 0; i < positions.Length; i++) buffer[positions[i]] = source[i];
    }

    /// <summary>The indices of the true elements, one array per axis, in row-major order.</summary>
    public static NDArray<long>[] NonZero(this NDArray<bool> mask)
    {
        ArgumentNullException.ThrowIfNull(mask);
        if (mask.Rank == 0) throw new ArgumentException("A scalar has no axes to index.", nameof(mask));
        var values = mask.Contiguous();
        int count = 0;
        foreach (var v in values) if (v) count++;
        var shape = mask.Shape;
        var result = new long[shape.Length][];
        for (int axis = 0; axis < result.Length; axis++) result[axis] = new long[count];
        var index = new int[shape.Length];
        for (int flat = 0, found = 0; flat < values.Length; flat++)
        {
            if (values[flat])
            {
                for (int axis = 0; axis < index.Length; axis++) result[axis][found] = index[axis];
                found++;
            }
            for (int axis = index.Length - 1; axis >= 0; axis--)
            {
                if (++index[axis] < shape[axis]) break;
                index[axis] = 0;
            }
        }
        return [.. result.Select(r => NDArray<long>.Owning(r, [count]))];
    }
}
