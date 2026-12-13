// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Runtime.CompilerServices;

namespace MathemaSharp.Arrays;

/// <summary>An n-dimensional array of one element type over a shared buffer. Element <c>[i0, i1, …]</c> is at
/// <c>Offset + i0·Strides[0] + i1·Strides[1] + …</c>; strides are counted in elements and may be negative (a reversed view) or zero
/// (a repeated one), so slicing, transposing, reversing and broadcasting copy nothing. Rank zero is a single element.
/// Writes through one view are seen by every view of the same buffer.
///
/// <para>The container accepts any element type. Operations are constrained by what they need: arithmetic by
/// <see cref="System.Numerics.INumberBase{TSelf}"/>, order by <see cref="System.Numerics.INumber{TSelf}"/>, functions such as the
/// exponential by the matching Generic Math interface.</para></summary>
public sealed partial class NDArray<T>
{
    readonly int[] shape;
    readonly int[] strides;

    /// <summary>The backing storage, shared with other views.</summary>
    public T[] Buffer { get; }
    /// <summary>Length of every axis.</summary>
    public ReadOnlySpan<int> Shape => shape;
    /// <summary>Signed distance, in elements, between neighbours along every axis.</summary>
    public ReadOnlySpan<int> Strides => strides;
    /// <summary>Position in the buffer of the element with all indices zero.</summary>
    public int Offset { get; }
    public int Rank => shape.Length;
    /// <summary>Number of elements, counting repeated ones.</summary>
    public int Size { get; }

    /// <summary>A view over an existing buffer: nothing is copied. Every reachable element must lie inside the buffer.</summary>
    public NDArray(T[] buffer, ReadOnlySpan<int> shape, ReadOnlySpan<int> strides, int offset = 0)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (shape.Length != strides.Length) throw new ArgumentException("Shape and strides differ in rank.", nameof(strides));
        Size = ShapeOps.SizeOf(shape);
        if (Size == 0)
        {
            if (offset < 0 || offset > buffer.Length) throw new ArgumentOutOfRangeException(nameof(offset), "View reaches outside the buffer.");
        }
        else
        {
            long first = offset, last = offset;
            for (int axis = 0; axis < shape.Length; axis++)
            {
                long extent = (long)(shape[axis] - 1) * strides[axis];
                if (extent < 0) first += extent; else last += extent;
            }
            if (first < 0 || last >= buffer.Length) throw new ArgumentOutOfRangeException(nameof(offset), "View reaches outside the buffer.");
        }
        Buffer = buffer;
        this.shape = shape.ToArray();
        this.strides = strides.ToArray();
        Offset = offset;
    }

    // Used where shape and strides are already private to the new view and known to be inside the buffer.
    NDArray(T[] buffer, int[] shape, int[] strides, int offset, int size)
    {
        Buffer = buffer;
        this.shape = shape;
        this.strides = strides;
        Offset = offset;
        Size = size;
    }

    // The arrays themselves, for NDSharp: it gives the result of an operation its own dynamic face without copying them.
    internal int[] ShapeArray => shape;
    internal int[] StridesArray => strides;

    internal static NDArray<T> Owning(T[] buffer, int[] shape)
        => new(buffer, shape, ShapeOps.ContiguousStrides(shape), 0, buffer.Length);

    internal static NDArray<T> Unchecked(T[] buffer, int[] shape, int[] strides, int offset)
        => new(buffer, shape, strides, offset, ShapeOps.SizeOf(shape));

    /// <summary>A new array of the given shape, filled with <c>default</c> (zero for the numeric types).</summary>
    public static NDArray<T> Zeros(params ReadOnlySpan<int> shape)
    {
        var dimensions = shape.ToArray();
        return Owning(new T[ShapeOps.SizeOf(dimensions)], dimensions);
    }

    /// <summary>A row-major view of the whole <paramref name="buffer"/> with the given shape: the buffer is shared, not copied.
    /// An empty shape needs a buffer of one element and gives a rank-zero array.</summary>
    public static NDArray<T> Wrap(T[] buffer, params ReadOnlySpan<int> shape)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        var dimensions = shape.ToArray();
        if (ShapeOps.SizeOf(dimensions) != buffer.Length) throw new ArgumentException($"{buffer.Length} values do not fill the shape {ShapeOps.Text(dimensions)}.", nameof(shape));
        return Owning(buffer, dimensions);
    }

    /// <summary>A new array with a copy of the values, in row-major order.</summary>
    public static NDArray<T> From(ReadOnlySpan<T> values, params ReadOnlySpan<int> shape) => Wrap(values.ToArray(), shape);

    /// <summary>A new vector with a copy of the values.</summary>
    public static NDArray<T> Vector(params ReadOnlySpan<T> values) => Owning(values.ToArray(), [values.Length]);

    /// <summary>A new matrix with a copy of a CLR rectangular array.</summary>
    public static NDArray<T> From(T[,] matrix)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        int rows = matrix.GetLength(0), columns = matrix.GetLength(1);
        var values = new T[matrix.Length];
        for (int i = 0; i < rows; i++)
            for (int j = 0; j < columns; j++) values[i * columns + j] = matrix[i, j];
        return Owning(values, [rows, columns]);
    }

    /// <summary>A new single element of rank zero.</summary>
    public static NDArray<T> Scalar(T value) => Owning([value], []);

    /// <summary>The element at a full set of indices, from zero. Negative indices are rejected.</summary>
    [IndexerName("Element")] // "Item" is the value of a one-element array, as in NumPy and Neural
    public ref T this[params ReadOnlySpan<int> indices] => ref Buffer[PositionOf(indices)];

    /// <summary>The position in <see cref="Buffer"/> of the element at <paramref name="indices"/>.</summary>
    public int PositionOf(params ReadOnlySpan<int> indices)
    {
        if (indices.Length != shape.Length) throw new ArgumentException($"{indices.Length} indices for an array of rank {shape.Length}.", nameof(indices));
        int position = Offset;
        for (int axis = 0; axis < indices.Length; axis++)
        {
            if ((uint)indices[axis] >= (uint)shape[axis]) throw new ArgumentOutOfRangeException(nameof(indices), $"Index {indices[axis]} is outside axis {axis} of length {shape[axis]}.");
            position += indices[axis] * strides[axis];
        }
        return position;
    }

    /// <summary>The value of an array with exactly one element.</summary>
    public T Item => Size == 1 ? Buffer[Offset] : throw new InvalidOperationException($"The array has {Size} elements, not one.");

    /// <summary>True when the elements are one row-major run of the buffer, starting at <see cref="Offset"/>.</summary>
    public bool IsContiguous => ShapeOps.IsContiguous(shape, strides);

    /// <summary>The elements as one span, without copying; only when <see cref="IsContiguous"/>.</summary>
    public Span<T> AsSpan() => !IsContiguous ? throw new InvalidOperationException("The view is not contiguous: use Copy() or ToArray().")
        : Size == 0 ? [] : Buffer.AsSpan(Offset, Size);

    /// <summary>The elements in row-major order, to be read only: the buffer itself when contiguous, a copy otherwise.</summary>
    public ReadOnlySpan<T> Contiguous() => IsContiguous ? AsSpan() : ToArray();

    /// <summary>A copy of the elements in row-major order.</summary>
    public T[] ToArray()
    {
        var result = new T[Size];
        CopyTo(result);
        return result;
    }

    /// <summary>Writes the elements in row-major order into <paramref name="destination"/>.</summary>
    public void CopyTo(Span<T> destination)
    {
        if (destination.Length < Size) throw new ArgumentException("The destination is too short.", nameof(destination));
        if (Size == 0) return;
        if (IsContiguous) { Buffer.AsSpan(Offset, Size).CopyTo(destination); return; }
        var walker = new Walker(shape, strides);
        int written = 0;
        do
        {
            int position = Offset + walker.Offset0;
            for (int i = 0; i < walker.Length; i++, position += walker.Stride0) destination[written++] = Buffer[position];
        }
        while (walker.Next());
    }

    /// <summary>Writes <paramref name="source"/>, broadcast to this shape, into the elements of this view. When both share a buffer the
    /// source is read before anything is written.</summary>
    public void CopyFrom(NDArray<T> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (ReferenceEquals(Buffer, source.Buffer)) source = source.Copy();
        var from = ShapeOps.BroadcastStrides(source.shape, source.strides, shape);
        if (Size == 0) return;
        var walker = new Walker(shape, strides, from);
        do
        {
            int to = Offset + walker.Offset0, at = source.Offset + walker.Offset1;
            if (walker.Stride0 == 1 && walker.Stride1 == 1) source.Buffer.AsSpan(at, walker.Length).CopyTo(Buffer.AsSpan(to, walker.Length));
            else
                for (int i = 0; i < walker.Length; i++, to += walker.Stride0, at += walker.Stride1) Buffer[to] = source.Buffer[at];
        }
        while (walker.Next());
    }

    /// <summary>A new contiguous array with the same values and shape.</summary>
    public NDArray<T> Copy() => Owning(ToArray(), (int[])shape.Clone());

    public override string ToString() => $"NDArray<{typeof(T).Name}> {ShapeOps.Text(shape)}";
}
