// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;

namespace MathemaSharp.Arrays;

/// <summary>Arithmetic of the arrays, in the element type's own arithmetic (integers wrap), with broadcasting.</summary>
public static class Arithmetic
{
    extension<T>(NDArray<T>) where T : INumberBase<T>
    {
        public static NDArray<T> operator +(NDArray<T> a, NDArray<T> b) => Elementwise.Apply<T, T, T, AddOperator<T>>(a, b);
        public static NDArray<T> operator -(NDArray<T> a, NDArray<T> b) => Elementwise.Apply<T, T, T, SubtractOperator<T>>(a, b);
        public static NDArray<T> operator *(NDArray<T> a, NDArray<T> b) => Elementwise.Apply<T, T, T, MultiplyOperator<T>>(a, b);
        public static NDArray<T> operator /(NDArray<T> a, NDArray<T> b) => Elementwise.Apply<T, T, T, DivideOperator<T>>(a, b);
        public static NDArray<T> operator +(NDArray<T> a, T b) => Elementwise.Apply<T, T, T, AddOperator<T>>(a, NDArray<T>.Scalar(b));
        public static NDArray<T> operator -(NDArray<T> a, T b) => Elementwise.Apply<T, T, T, SubtractOperator<T>>(a, NDArray<T>.Scalar(b));
        public static NDArray<T> operator *(NDArray<T> a, T b) => Elementwise.Apply<T, T, T, MultiplyOperator<T>>(a, NDArray<T>.Scalar(b));
        public static NDArray<T> operator /(NDArray<T> a, T b) => Elementwise.Apply<T, T, T, DivideOperator<T>>(a, NDArray<T>.Scalar(b));
        public static NDArray<T> operator +(T a, NDArray<T> b) => Elementwise.Apply<T, T, T, AddOperator<T>>(NDArray<T>.Scalar(a), b);
        public static NDArray<T> operator -(T a, NDArray<T> b) => Elementwise.Apply<T, T, T, SubtractOperator<T>>(NDArray<T>.Scalar(a), b);
        public static NDArray<T> operator *(T a, NDArray<T> b) => Elementwise.Apply<T, T, T, MultiplyOperator<T>>(NDArray<T>.Scalar(a), b);
        public static NDArray<T> operator /(T a, NDArray<T> b) => Elementwise.Apply<T, T, T, DivideOperator<T>>(NDArray<T>.Scalar(a), b);
        public static NDArray<T> operator -(NDArray<T> a) => Elementwise.Apply<T, T, NegateOperator<T>>(a);
    }
}

public readonly struct AddOperator<T> : IBinaryOperator<T, T, T> where T : INumberBase<T> { public static T Invoke(T left, T right) => left + right; }
public readonly struct SubtractOperator<T> : IBinaryOperator<T, T, T> where T : INumberBase<T> { public static T Invoke(T left, T right) => left - right; }
public readonly struct MultiplyOperator<T> : IBinaryOperator<T, T, T> where T : INumberBase<T> { public static T Invoke(T left, T right) => left * right; }
public readonly struct DivideOperator<T> : IBinaryOperator<T, T, T> where T : INumberBase<T> { public static T Invoke(T left, T right) => left / right; }
public readonly struct NegateOperator<T> : IUnaryOperator<T, T> where T : INumberBase<T> { public static T Invoke(T value) => -value; }
