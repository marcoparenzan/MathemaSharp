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
            Span<bool> seen = stackalloc bool[shape.Length];
            for (int i = 0; i < axes.Length; i++)
            {
                order[i] = ShapeOps.NormalizeAxis(axes[i], shape.Length);
                if (seen[order[i]]) throw new ArgumentException("The axes must be a permutation.", nameof(axes));
                seen[order[i]] = true;
            }
        }
        var dimensions = new int[shape.Length];
        var steps = new int[shape.Length];
        for (int i = 0; i < order.Length; i++) { dimensions[i] = shape[order[i]]; steps[i] = strides[order[i]]; }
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
        int at = ShapeOps.NormalizeAxis(axis, shape.Length + 1);
        var dimensions = shape.ToList();
        var steps = strides.ToList();
        dimensions.Insert(at, 1);
        steps.Insert(at, 0);
        return Unchecked(Buffer, [.. dimensions], [.. steps], Offset);
    }

    /// <summary>Removes the axes of length one, or only <paramref name="axis"/>.</summary>
    public NDArray<T> Squeeze(int? axis = null)
    {
        int only = axis is int value ? ShapeOps.NormalizeAxis(value, shape.Length) : -1;
        if (only >= 0 && shape[only] != 1) throw new ArgumentException($"Axis {axis} has length {shape[only]}, not one.", nameof(axis));
        var keep = Enumerable.Range(0, shape.Length).Where(i => only >= 0 ? i != only : shape[i] != 1).ToArray();
        return Unchecked(Buffer, keep.Select(i => shape[i]).ToArray(), keep.Select(i => strides[i]).ToArray(), Offset);
    }

    /// <summary>A view with one axis walked backwards.</summary>
    public NDArray<T> Flip(int axis)
    {
        int at = ShapeOps.NormalizeAxis(axis, shape.Length);
        var steps = (int[])strides.Clone();
        steps[at] = -steps[at];
        int offset = Size == 0 ? Offset : Offset + (shape[at] - 1) * strides[at];
        return Unchecked(Buffer, (int[])shape.Clone(), steps, offset);
    }
}
