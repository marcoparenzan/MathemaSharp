// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;

namespace MathemaSharp.Arrays;

/// <summary>Elementwise functions. Each asks only for the Generic Math interface that provides it.</summary>
public static class Functions
{
    public static NDArray<T> Abs<T>(this NDArray<T> a) where T : INumberBase<T> => Elementwise.Apply<T, T, AbsOperator<T>>(a);
    public static NDArray<T> Sqrt<T>(this NDArray<T> a) where T : IRootFunctions<T> => Elementwise.Apply<T, T, SqrtOperator<T>>(a);
    public static NDArray<T> Exp<T>(this NDArray<T> a) where T : IExponentialFunctions<T> => Elementwise.Apply<T, T, ExpOperator<T>>(a);
    public static NDArray<T> Log<T>(this NDArray<T> a) where T : ILogarithmicFunctions<T> => Elementwise.Apply<T, T, LogOperator<T>>(a);
    public static NDArray<T> Sin<T>(this NDArray<T> a) where T : ITrigonometricFunctions<T> => Elementwise.Apply<T, T, SinOperator<T>>(a);
    public static NDArray<T> Cos<T>(this NDArray<T> a) where T : ITrigonometricFunctions<T> => Elementwise.Apply<T, T, CosOperator<T>>(a);
    public static NDArray<T> Tanh<T>(this NDArray<T> a) where T : IHyperbolicFunctions<T> => Elementwise.Apply<T, T, TanhOperator<T>>(a);
    /// <summary>The larger of each pair; a NaN on either side gives NaN.</summary>
    /// <summary>Rounds to <paramref name="decimals"/> decimal places, half to even, by scaling with a power of ten as NumPy does;
    /// a negative count rounds to tens, hundreds and so on.</summary>
    public static NDArray<T> Round<T>(this NDArray<T> a, int decimals) where T : IFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(a);
        T scale = T.Pow(T.CreateTruncating(10), T.CreateTruncating(Math.Abs(decimals)));
        var values = a.Contiguous();
        var result = new T[values.Length];
        for (int i = 0; i < values.Length; i++)
            result[i] = decimals >= 0
                ? T.Round(values[i] * scale, MidpointRounding.ToEven) / scale
                : T.Round(values[i] / scale, MidpointRounding.ToEven) * scale;
        return NDArray<T>.Owning(result, a.Shape.ToArray());
    }

    public static NDArray<T> Maximum<T>(this NDArray<T> a, NDArray<T> b) where T : INumber<T> => Elementwise.Apply<T, T, T, MaximumOperator<T>>(a, b);
    /// <summary>The smaller of each pair; a NaN on either side gives NaN.</summary>
    public static NDArray<T> Minimum<T>(this NDArray<T> a, NDArray<T> b) where T : INumber<T> => Elementwise.Apply<T, T, T, MinimumOperator<T>>(a, b);

    /// <summary>The values in another numeric type; a value that does not fit throws.</summary>
    public static NDArray<TResult> ConvertChecked<T, TResult>(this NDArray<T> a) where T : INumberBase<T> where TResult : INumberBase<TResult>
        => Elementwise.Apply<T, TResult, CheckedOperator<T, TResult>>(a);
}

public readonly struct AbsOperator<T> : IUnaryOperator<T, T> where T : INumberBase<T> { public static T Invoke(T value) => T.Abs(value); }
public readonly struct SqrtOperator<T> : IUnaryOperator<T, T> where T : IRootFunctions<T> { public static T Invoke(T value) => T.Sqrt(value); }
public readonly struct ExpOperator<T> : IUnaryOperator<T, T> where T : IExponentialFunctions<T> { public static T Invoke(T value) => T.Exp(value); }
public readonly struct LogOperator<T> : IUnaryOperator<T, T> where T : ILogarithmicFunctions<T> { public static T Invoke(T value) => T.Log(value); }
public readonly struct SinOperator<T> : IUnaryOperator<T, T> where T : ITrigonometricFunctions<T> { public static T Invoke(T value) => T.Sin(value); }
public readonly struct CosOperator<T> : IUnaryOperator<T, T> where T : ITrigonometricFunctions<T> { public static T Invoke(T value) => T.Cos(value); }
public readonly struct TanhOperator<T> : IUnaryOperator<T, T> where T : IHyperbolicFunctions<T> { public static T Invoke(T value) => T.Tanh(value); }
public readonly struct MaximumOperator<T> : IBinaryOperator<T, T, T> where T : INumber<T> { public static T Invoke(T left, T right) => T.Max(left, right); }
public readonly struct MinimumOperator<T> : IBinaryOperator<T, T, T> where T : INumber<T> { public static T Invoke(T left, T right) => T.Min(left, right); }
public readonly struct CheckedOperator<T, TResult> : IUnaryOperator<T, TResult> where T : INumberBase<T> where TResult : INumberBase<TResult>
{ public static TResult Invoke(T value) => TResult.CreateChecked(value); }
