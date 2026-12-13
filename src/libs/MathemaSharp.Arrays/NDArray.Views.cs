// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
namespace MathemaSharp.Arrays;

public sealed partial class NDArray<T>
{
    /// <summary>A view selecting along the leading axes; the axes not mentioned are taken whole. Nothing is copied.
    /// <c>a.View(.., 1)</c> is the second column, <c>a.View(Selector.Slice(step: -1))</c> the rows backwards.</summary>
    public NDArray<T> View(params ReadOnlySpan<Selector> selectors)
    {
        var dimensions = new List<int>(shape.Length);
        var steps = new List<int>(shape.Length);
        int offset = Offset, axis = 0;
        foreach (var selector in selectors)
        {
            if (selector.IsNewAxis) { dimensions.Add(1); steps.Add(0); continue; }
            if (axis >= shape.Length) throw new ArgumentException($"Too many selectors for an array of rank {shape.Length}.", nameof(selectors));
            var (start, count, step) = selector.Resolve(shape[axis]);
            if (count != 0) offset += start * strides[axis];
            if (count >= 0) { dimensions.Add(count); steps.Add(checked(strides[axis] * step)); }
            axis++;
        }
        for (; axis < shape.Length; axis++) { dimensions.Add(shape[axis]); steps.Add(strides[axis]); }
        return Unchecked(Buffer, [.. dimensions], [.. steps], offset);
    }

    /// <summary>The axes permuted; without arguments, reversed.</summary>
    public NDArray<T> Transpose(params ReadOnlySpan<int> axes)
    {
        var order = new int[shape.Length];
        if (axes.Length == 0)
            for (int i = 0; i < order.Length; i++) order[i] = shape.Length - 1 - i;
        else
        {
            if (axes.Length != shape.Length) throw new ArgumentException("The axes must be a permutation.", nameof(axes));
            for (int i = 0; i < axes.Length; i++) order[i] = ShapeOps.NormalizeAxis(axes[i], shape.Length);
        }
        var (dimensions, steps) = ShapeOps.Permute(shape, strides, order);
        return Unchecked(Buffer, dimensions, steps, Offset);
    }

    public NDArray<T> SwapAxes(int first, int second)
    {
        int a = ShapeOps.NormalizeAxis(first, shape.Length), b = ShapeOps.NormalizeAxis(second, shape.Length);
        var order = new int[shape.Length];
        for (int i = 0; i < order.Length; i++) order[i] = i == a ? b : i == b ? a : i;
        return Transpose(order);
    }

    public NDArray<T> MoveAxis(int source, int destination)
    {
        int from = ShapeOps.NormalizeAxis(source, shape.Length), to = ShapeOps.NormalizeAxis(destination, shape.Length);
        var order = Enumerable.Range(0, shape.Length).Where(i => i != from).ToList();
        order.Insert(to, from);
        return Transpose(order.ToArray());
    }

    /// <summary>The same elements in the same row-major order with another shape: a view when the strides allow it, a copy otherwise.
    /// One length may be −1 and is then deduced.</summary>
    public NDArray<T> Reshape(params ReadOnlySpan<int> newShape)
    {
        var dimensions = newShape.ToArray();
        int unknown = Array.IndexOf(dimensions, -1);
        if (unknown >= 0)
        {
            dimensions[unknown] = 1;
            int known = ShapeOps.SizeOf(dimensions);
            if (known == 0 || Size % known != 0) throw new ArgumentException($"Cannot deduce the missing length of {ShapeOps.Text(newShape)} from {Size} elements.", nameof(newShape));
            dimensions[unknown] = Size / known;
        }
        if (ShapeOps.SizeOf(dimensions) != Size) throw new ArgumentException($"Cannot reshape {Size} elements into {ShapeOps.Text(newShape)}.", nameof(newShape));
        return ShapeOps.TryReshape(shape, strides, dimensions, out var steps)
            ? Unchecked(Buffer, dimensions, steps, Offset)
            : Owning(ToArray(), dimensions);
    }

    /// <summary>A view repeating the axes of length one (and the missing leading ones) up to <paramref name="target"/>.</summary>
    public NDArray<T> BroadcastTo(params ReadOnlySpan<int> target)
        => Unchecked(Buffer, target.ToArray(), ShapeOps.BroadcastStrides(shape, strides, target), Offset);

    public NDArray<T> ExpandDims(int axis)
    {
        var (dimensions, steps) = ShapeOps.ExpandDims(shape, strides, axis);
        return Unchecked(Buffer, dimensions, steps, Offset);
    }

    /// <summary>Removes the axes of length one, or only <paramref name="axis"/>.</summary>
    public NDArray<T> Squeeze(int? axis = null)
    {
        var (dimensions, steps) = ShapeOps.Squeeze(shape, strides, axis);
        return Unchecked(Buffer, dimensions, steps, Offset);
    }

    /// <summary>A view with one axis walked backwards.</summary>
    public NDArray<T> Flip(int axis)
    {
        int at = ShapeOps.NormalizeAxis(axis, shape.Length);
        var steps = (int[])strides.Clone();
        int offset = ShapeOps.Flip(shape, steps, Offset, at);
        return Unchecked(Buffer, (int[])shape.Clone(), steps, offset);
    }

    /// <summary>A view of <paramref name="length"/> positions of one axis, starting at <paramref name="start"/>.</summary>
    public NDArray<T> Narrow(int axis, int start, int length)
    {
        int at = ShapeOps.NormalizeAxis(axis, shape.Length);
        if (start < 0 || length < 0 || start > shape[at] - length) throw new ArgumentOutOfRangeException(nameof(start), $"Positions {start} to {start + length} are outside axis {at} of length {shape[at]}.");
        var dimensions = (int[])shape.Clone();
        dimensions[at] = length;
        int offset = length == 0 ? Offset : Offset + start * strides[at];
        return Unchecked(Buffer, dimensions, (int[])strides.Clone(), offset);
    }
}
