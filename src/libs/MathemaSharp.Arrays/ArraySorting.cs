// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using MathemaSharp.Kernels;

namespace MathemaSharp.Arrays;

/// <summary>Sorting along an axis and binary search, with NumPy's order: NaN last, and complex numbers by real part, then imaginary.</summary>
public static class ArraySorting
{
    /// <summary>A sorted copy along one axis. Not stable.</summary>
    public static NDArray<T> Sort<T>(this NDArray<T> a, int axis = -1) where T : INumber<T>
    {
        var (lane, result) = Prepare<T, T>(a, axis);
        if (result.Length > 0) Sorting.Sort<T>(a.Contiguous(), lane, result);
        return NDArray<T>.Owning(result, a.Shape.ToArray());
    }

    public static NDArray<Complex> Sort(this NDArray<Complex> a, int axis = -1)
    {
        var (lane, result) = Prepare<Complex, Complex>(a, axis);
        if (result.Length > 0) Sorting.SortComplex(a.Contiguous(), lane, result);
        return NDArray<Complex>.Owning(result, a.Shape.ToArray());
    }

    /// <summary>The positions that sort each lane, stably: equal elements keep their order.</summary>
    public static NDArray<long> ArgSort<T>(this NDArray<T> a, int axis = -1) where T : INumber<T>
    {
        var (lane, order) = Prepare<T, int>(a, axis);
        if (order.Length > 0) Sorting.ArgSort<T>(a.Contiguous(), lane, order);
        return Positions(order, a.Shape.ToArray());
    }

    public static NDArray<long> ArgSort(this NDArray<Complex> a, int axis = -1)
    {
        var (lane, order) = Prepare<Complex, int>(a, axis);
        if (order.Length > 0) Sorting.ArgSortComplex(a.Contiguous(), lane, order);
        return Positions(order, a.Shape.ToArray());
    }

    /// <summary>For each of <paramref name="values"/>, the position at which it would be inserted in <paramref name="sorted"/> (its elements
    /// in row-major order) to keep it sorted: before the equal elements, or after them on the right side.</summary>
    public static NDArray<long> SearchSorted<T>(this NDArray<T> sorted, NDArray<T> values, SearchSide side = SearchSide.Left) where T : INumber<T>
    {
        ArgumentNullException.ThrowIfNull(sorted);
        ArgumentNullException.ThrowIfNull(values);
        var found = new int[values.Size];
        Sorting.SearchSorted<T>(sorted.Contiguous(), values.Contiguous(), found, side);
        return Positions(found, values.Shape.ToArray());
    }

    public static NDArray<long> SearchSorted(this NDArray<Complex> sorted, NDArray<Complex> values, SearchSide side = SearchSide.Left)
    {
        ArgumentNullException.ThrowIfNull(sorted);
        ArgumentNullException.ThrowIfNull(values);
        var found = new int[values.Size];
        Sorting.SearchSortedComplex(sorted.Contiguous(), values.Contiguous(), found, side);
        return Positions(found, values.Shape.ToArray());
    }

    static (Lane, TResult[]) Prepare<T, TResult>(NDArray<T> a, int axis)
    {
        ArgumentNullException.ThrowIfNull(a);
        int at = ShapeOps.NormalizeAxis(axis, a.Rank);
        return (a.Size > 0 ? Lane.ForRowMajorAxis(a.Shape, at) : default, new TResult[a.Size]);
    }

    static NDArray<long> Positions(int[] positions, int[] shape)
    {
        var result = new long[positions.Length];
        for (int i = 0; i < result.Length; i++) result[i] = positions[i];
        return NDArray<long>.Owning(result, shape);
    }
}
