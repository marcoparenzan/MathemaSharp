// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
namespace MathemaSharp.Arrays;

/// <summary>A function of one element, as a type: the loop is compiled for it, with no delegate call.</summary>
public interface IUnaryOperator<T, TResult>
{
    static abstract TResult Invoke(T value);
}

/// <summary>A function of two elements, as a type.</summary>
public interface IBinaryOperator<TLeft, TRight, TResult>
{
    static abstract TResult Invoke(TLeft left, TRight right);
}

/// <summary>The elementwise engine every operation goes through: any layout in, a new row-major array out, with broadcasting.
/// Code that needs an operation this library does not have writes an operator type and calls these methods.</summary>
public static class Elementwise
{
    public static NDArray<TResult> Apply<T, TResult, TOperator>(NDArray<T> a) where TOperator : IUnaryOperator<T, TResult>
    {
        ArgumentNullException.ThrowIfNull(a);
        var result = new TResult[a.Size];
        if (a.Size > 0)
        {
            var walker = new Walker(a.Shape, a.Strides);
            var source = a.Buffer;
            int written = 0;
            do
            {
                int position = a.Offset + walker.Offset0;
                if (walker.Stride0 == 1)
                {
                    var run = source.AsSpan(position, walker.Length);
                    var target = result.AsSpan(written, walker.Length);
                    for (int i = 0; i < run.Length; i++) target[i] = TOperator.Invoke(run[i]);
                    written += walker.Length;
                }
                else
                    for (int i = 0; i < walker.Length; i++, position += walker.Stride0) result[written++] = TOperator.Invoke(source[position]);
            }
            while (walker.Next());
        }
        return NDArray<TResult>.Owning(result, a.Shape.ToArray());
    }

    public static NDArray<TResult> Apply<TLeft, TRight, TResult, TOperator>(NDArray<TLeft> a, NDArray<TRight> b)
        where TOperator : IBinaryOperator<TLeft, TRight, TResult>
        => Run<TLeft, TRight, TResult, Typed<TLeft, TRight, TResult, TOperator>>(a, b, default);

    /// <summary>Elementwise over two arrays, broadcast together, with a delegate: convenient, and slower than an operator type.</summary>
    public static NDArray<TResult> Combine<TLeft, TRight, TResult>(this NDArray<TLeft> a, NDArray<TRight> b, Func<TLeft, TRight, TResult> function)
    {
        ArgumentNullException.ThrowIfNull(function);
        return Run<TLeft, TRight, TResult, Delegated<TLeft, TRight, TResult>>(a, b, new(function));
    }

    // one loop for both: a struct per kind of function, so that an operator type is still compiled into it
    interface IPair<TLeft, TRight, TResult>
    {
        TResult Invoke(TLeft left, TRight right);
    }

    readonly struct Typed<TLeft, TRight, TResult, TOperator> : IPair<TLeft, TRight, TResult> where TOperator : IBinaryOperator<TLeft, TRight, TResult>
    {
        public TResult Invoke(TLeft left, TRight right) => TOperator.Invoke(left, right);
    }

    readonly struct Delegated<TLeft, TRight, TResult>(Func<TLeft, TRight, TResult> function) : IPair<TLeft, TRight, TResult>
    {
        public TResult Invoke(TLeft left, TRight right) => function(left, right);
    }

    static NDArray<TResult> Run<TLeft, TRight, TResult, TPair>(NDArray<TLeft> a, NDArray<TRight> b, TPair pair)
        where TPair : struct, IPair<TLeft, TRight, TResult>
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var shape = a.Shape.SequenceEqual(b.Shape) ? a.Shape.ToArray() : ShapeOps.Broadcast(a.Shape, b.Shape);
        var result = new TResult[ShapeOps.SizeOf(shape)];
        if (result.Length > 0)
        {
            var walker = new Walker(shape, ShapeOps.BroadcastStrides(a.Shape, a.Strides, shape), ShapeOps.BroadcastStrides(b.Shape, b.Strides, shape));
            var left = a.Buffer;
            var right = b.Buffer;
            int written = 0;
            do
            {
                int p = a.Offset + walker.Offset0, q = b.Offset + walker.Offset1;
                if (walker.Stride0 == 1 && walker.Stride1 == 1)
                {
                    var x = left.AsSpan(p, walker.Length);
                    var y = right.AsSpan(q, walker.Length);
                    var target = result.AsSpan(written, walker.Length);
                    for (int i = 0; i < x.Length; i++) target[i] = pair.Invoke(x[i], y[i]);
                    written += walker.Length;
                }
                else
                    for (int i = 0; i < walker.Length; i++, p += walker.Stride0, q += walker.Stride1) result[written++] = pair.Invoke(left[p], right[q]);
            }
            while (walker.Next());
        }
        return NDArray<TResult>.Owning(result, shape);
    }

    /// <summary>Takes from <paramref name="whenTrue"/> where <paramref name="condition"/> holds and from <paramref name="whenFalse"/>
    /// elsewhere, the three broadcast together: NumPy's <c>where</c>.</summary>
    public static NDArray<T> Select<T>(NDArray<bool> condition, NDArray<T> whenTrue, NDArray<T> whenFalse)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentNullException.ThrowIfNull(whenTrue);
        ArgumentNullException.ThrowIfNull(whenFalse);
        var shape = ShapeOps.Broadcast(ShapeOps.Broadcast(condition.Shape, whenTrue.Shape), whenFalse.Shape);
        var result = new T[ShapeOps.SizeOf(shape)];
        if (result.Length > 0)
        {
            var walker = new Walker(shape, ShapeOps.BroadcastStrides(condition.Shape, condition.Strides, shape),
                ShapeOps.BroadcastStrides(whenTrue.Shape, whenTrue.Strides, shape), ShapeOps.BroadcastStrides(whenFalse.Shape, whenFalse.Strides, shape));
            var choose = condition.Buffer;
            var left = whenTrue.Buffer;
            var right = whenFalse.Buffer;
            int written = 0;
            do
            {
                int c = condition.Offset + walker.Offset0, p = whenTrue.Offset + walker.Offset1, q = whenFalse.Offset + walker.Offset2;
                for (int i = 0; i < walker.Length; i++, c += walker.Stride0, p += walker.Stride1, q += walker.Stride2)
                    result[written++] = choose[c] ? left[p] : right[q];
            }
            while (walker.Next());
        }
        return NDArray<T>.Owning(result, shape);
    }

    /// <summary>Elementwise with a delegate: convenient, and slower than an operator type.</summary>
    public static NDArray<TResult> Map<T, TResult>(this NDArray<T> a, Func<T, TResult> function)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(function);
        var values = a.Contiguous();
        var result = new TResult[values.Length];
        for (int i = 0; i < values.Length; i++) result[i] = function(values[i]);
        return NDArray<TResult>.Owning(result, a.Shape.ToArray());
    }

    /// <summary>Replaces every element of <paramref name="target"/> with a function of it and of <paramref name="value"/>, broadcast to
    /// the target's shape. No array is allocated: this is what an optimiser needs. When both share a buffer with different layouts,
    /// <paramref name="value"/> is copied first.</summary>
    public static void Update<T, TValue, TOperator>(NDArray<T> target, NDArray<TValue> value) where TOperator : IBinaryOperator<T, TValue, T>
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(value);
        if (ReferenceEquals(target.Buffer, value.Buffer)
            && !(target.Offset == value.Offset && target.Shape.SequenceEqual(value.Shape) && target.Strides.SequenceEqual(value.Strides)))
            value = value.Copy();
        var strides = ShapeOps.BroadcastStrides(value.Shape, value.Strides, target.Shape);
        if (target.Size == 0) return;
        var walker = new Walker(target.Shape, target.Strides, strides);
        var destination = target.Buffer;
        var source = value.Buffer;
        do
        {
            int p = target.Offset + walker.Offset0, q = value.Offset + walker.Offset1;
            for (int i = 0; i < walker.Length; i++, p += walker.Stride0, q += walker.Stride1) destination[p] = TOperator.Invoke(destination[p], source[q]);
        }
        while (walker.Next());
    }
}
