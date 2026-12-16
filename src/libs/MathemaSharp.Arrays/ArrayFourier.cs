// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using MathemaSharp.Kernels;

namespace MathemaSharp.Arrays;

/// <summary>
/// The discrete Fourier transform along an axis, computed in the element type. The transform of a line is <see cref="Fourier"/> of
/// <c>MathemaSharp.Kernels</c>; this class crops or zero-pads every line to <c>n</c>, applies the norm and puts the lines back.
/// Lengths and scales are those of <c>numpy.fft</c>. A transform over several axes is one call per axis.
/// </summary>
public static class ArrayFourier
{
    /// <summary>The forward transform of complex lines (NumPy <c>fft</c>).</summary>
    public static NDArray<Complex<T>> Fft<T>(this NDArray<Complex<T>> a, int? n = null, int axis = -1, FourierNorm norm = FourierNorm.Backward)
        where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
        => Transform(a, n, axis, norm, inverse: false, hermitian: false);

    /// <summary>The inverse transform (NumPy <c>ifft</c>).</summary>
    public static NDArray<Complex<T>> Ifft<T>(this NDArray<Complex<T>> a, int? n = null, int axis = -1, FourierNorm norm = FourierNorm.Backward)
        where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
        => Transform(a, n, axis, norm, inverse: true, hermitian: false);

    /// <summary>The whole spectrum of real lines, exactly Hermitian (NumPy <c>fft</c> of real input).</summary>
    public static NDArray<Complex<T>> Fft<T>(this NDArray<T> a, int? n = null, int axis = -1, FourierNorm norm = FourierNorm.Backward)
        where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        ArgumentNullException.ThrowIfNull(a);
        return Transform(a.Map(x => new Complex<T>(x, T.Zero)), n, axis, norm, inverse: false, hermitian: true);
    }

    /// <summary>The first <c>n/2 + 1</c> coefficients of the transform of real lines (NumPy <c>rfft</c>).</summary>
    public static NDArray<Complex<T>> Rfft<T>(this NDArray<T> a, int? n = null, int axis = -1, FourierNorm norm = FourierNorm.Backward)
        where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        var full = a.Fft(n, axis, norm);
        int at = ShapeOps.NormalizeAxis(axis, a.Rank);
        var moved = full.MoveAxis(at, -1);
        int length = moved.Shape[^1], keep = length / 2 + 1;
        var shape = moved.Shape.ToArray();
        int lines = moved.Size / length;
        var source = moved.Contiguous();
        var half = new Complex<T>[checked(lines * keep)];
        for (int line = 0; line < lines; line++) source.Slice(line * length, keep).CopyTo(half.AsSpan(line * keep, keep));
        shape[^1] = keep;
        return NDArray<Complex<T>>.Wrap(half, shape).MoveAxis(-1, at);
    }

    /// <summary>The real lines of length <paramref name="n"/> (by default <c>2·(m − 1)</c>) whose half spectra are given (NumPy <c>irfft</c>).</summary>
    public static NDArray<T> Irfft<T>(this NDArray<Complex<T>> a, int? n = null, int axis = -1, FourierNorm norm = FourierNorm.Backward)
        where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        ArgumentNullException.ThrowIfNull(a);
        int at = ShapeOps.NormalizeAxis(axis, a.Rank);
        var moved = a.MoveAxis(at, -1);
        int length = n ?? 2 * (moved.Shape[^1] - 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(length, 1, nameof(n));
        var shape = moved.Shape.ToArray();
        int lines = LineCount(shape), present = shape[^1], half = length / 2 + 1;
        var source = moved.Contiguous();
        var result = new T[checked(lines * length)];
        var spectrum = new Complex<T>[half];
        T scale = Fourier.Scale<T>(norm, length, inverse: true);
        for (int line = 0; line < lines; line++)
        {
            Fill<T>(spectrum, source.Slice(line * present, present));
            Fourier.InverseReal<T>(spectrum, result.AsSpan(line * length, length), scale);
        }
        shape[^1] = length;
        return NDArray<T>.Wrap(result, shape).MoveAxis(-1, at);
    }

    static NDArray<Complex<T>> Transform<T>(NDArray<Complex<T>> a, int? n, int axis, FourierNorm norm, bool inverse, bool hermitian)
        where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        ArgumentNullException.ThrowIfNull(a);
        int at = ShapeOps.NormalizeAxis(axis, a.Rank);
        var moved = a.MoveAxis(at, -1);
        int present = moved.Shape[^1], length = n ?? present;
        ArgumentOutOfRangeException.ThrowIfLessThan(length, 1, nameof(n));
        var shape = moved.Shape.ToArray();
        int lines = LineCount(shape);
        var source = moved.Contiguous();
        var result = new Complex<T>[checked(lines * length)];
        T scale = Fourier.Scale<T>(norm, length, inverse);
        for (int l = 0; l < lines; l++)
        {
            var line = result.AsSpan(l * length, length);
            Fill<T>(line, source.Slice(l * present, present));
            Fourier.Transform(line, inverse);
            if (hermitian) Fourier.MakeHermitian(line);
            if (scale == T.One) continue;
            for (int i = 0; i < line.Length; i++) line[i] = new(line[i].Real * scale, line[i].Imaginary * scale);
        }
        shape[^1] = length;
        return NDArray<Complex<T>>.Wrap(result, shape).MoveAxis(-1, at);
    }

    static int LineCount(int[] shape)
    {
        int lines = 1;
        for (int i = 0; i < shape.Length - 1; i++) lines = checked(lines * shape[i]);
        return lines;
    }

    // crops or zero-pads one line
    static void Fill<T>(Span<Complex<T>> target, ReadOnlySpan<Complex<T>> source) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        int kept = Math.Min(target.Length, source.Length);
        source[..kept].CopyTo(target);
        target[kept..].Fill(new(T.Zero, T.Zero));
    }
}
