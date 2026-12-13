// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;

namespace MathemaSharp.Arrays;

/// <summary>Complex product, quotient and reciprocal as NumPy computes them on x86-64: the product with fused multiply-add, the other two
/// with Smith's algorithm. The operators of .NET's complex types differ from these in the last bits (8725 of 20 000 products in the measurement of
/// ARRAYS-LOG.md), so the arrays keep the operators of the type and a caller that needs NumPy's bits asks for these.</summary>
public static class FusedComplex
{
    public static Complex<T> Multiply<T>(Complex<T> a, Complex<T> b) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
        => new(T.FusedMultiplyAdd(a.Real, b.Real, -(a.Imaginary * b.Imaginary)),
               T.FusedMultiplyAdd(a.Real, b.Imaginary, a.Imaginary * b.Real));

    /// <summary>NumPy's <c>reciprocal</c>, which is not the quotient of one by the value: the last bits differ, and the reciprocal of
    /// zero is NaN in both parts.</summary>
    public static Complex<T> Reciprocal<T>(Complex<T> value) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        if (T.Abs(value.Imaginary) <= T.Abs(value.Real))
        {
            T ratio = value.Imaginary / value.Real, divisor = value.Real + value.Imaginary * ratio;
            return new(T.One / divisor, -ratio / divisor);
        }
        else
        {
            T ratio = value.Real / value.Imaginary, divisor = value.Real * ratio + value.Imaginary;
            return new(ratio / divisor, -T.One / divisor);
        }
    }

    public static Complex<T> Divide<T>(Complex<T> a, Complex<T> b) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        T realSize = T.Abs(b.Real), imaginarySize = T.Abs(b.Imaginary);
        if (realSize >= imaginarySize)
        {
            if (T.IsZero(realSize) && T.IsZero(imaginarySize)) return new(a.Real / realSize, a.Imaginary / realSize);
            T ratio = b.Imaginary / b.Real, scale = T.One / (b.Real + b.Imaginary * ratio);
            return new((a.Real + a.Imaginary * ratio) * scale, (a.Imaginary - a.Real * ratio) * scale);
        }
        else
        {
            T ratio = b.Real / b.Imaginary, scale = T.One / (b.Imaginary + b.Real * ratio);
            return new((a.Real * ratio + a.Imaginary) * scale, (a.Imaginary * ratio - a.Real) * scale);
        }
    }
}

public readonly struct FusedComplexMultiplyOperator<T> : IBinaryOperator<Complex<T>, Complex<T>, Complex<T>> where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
{ public static Complex<T> Invoke(Complex<T> left, Complex<T> right) => FusedComplex.Multiply(left, right); }

public readonly struct FusedComplexDivideOperator<T> : IBinaryOperator<Complex<T>, Complex<T>, Complex<T>> where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
{ public static Complex<T> Invoke(Complex<T> left, Complex<T> right) => FusedComplex.Divide(left, right); }
