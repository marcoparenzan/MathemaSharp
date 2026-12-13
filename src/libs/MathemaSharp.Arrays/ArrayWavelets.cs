// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using MathemaSharp.Kernels;

namespace MathemaSharp.Arrays;

/// <summary>One level of the discrete wavelet transform along an axis, and its inverse. The transform of a line is
/// <see cref="WaveletTransform"/> of <c>MathemaSharp.Kernels</c>: PyWavelets' modes and output lengths, computed in the element type.</summary>
public static class ArrayWavelets
{
    /// <summary>The approximation and detail coefficients of every line along <paramref name="axis"/>.</summary>
    public static (NDArray<T> Approximation, NDArray<T> Detail) Dwt<T>(this NDArray<T> a, WaveletFilterBank wavelet, string mode = "symmetric", int axis = -1)
        where T : IFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(wavelet);
        int at = ShapeOps.NormalizeAxis(axis, a.Rank);
        var moved = a.MoveAxis(at, -1);
        int length = moved.Shape[^1];
        int output = WaveletTransform.CoeffLength(length, wavelet.FilterLength, mode);
        var values = moved.Contiguous();
        int lines = moved.Size / Math.Max(length, 1);
        var approximation = new T[checked(lines * output)];
        var detail = new T[approximation.Length];
        for (int line = 0; line < lines; line++)
        {
            var (low, high) = WaveletTransform.Dwt(values.Slice(line * length, length), wavelet, mode);
            low.CopyTo(approximation, line * output);
            high.CopyTo(detail, line * output);
        }
        int[] shape = [.. moved.Shape[..^1], output];
        return (Back(approximation, shape, at), Back(detail, shape, at));
    }

    /// <summary>The signal from its coefficients; either array may be null, and counts as zero.</summary>
    public static NDArray<T> Idwt<T>(NDArray<T>? approximation, NDArray<T>? detail, WaveletFilterBank wavelet, string mode = "symmetric", int axis = -1)
        where T : IFloatingPointIeee754<T>
    {
        var any = approximation ?? detail ?? throw new ArgumentNullException(nameof(approximation), "At least one array of coefficients is needed.");
        ArgumentNullException.ThrowIfNull(wavelet);
        if (approximation is not null && detail is not null && !approximation.Shape.SequenceEqual(detail.Shape))
            throw new ArgumentException("The approximation and detail coefficients differ in shape.", nameof(detail));
        int at = ShapeOps.NormalizeAxis(axis, any.Rank);
        var low = approximation?.MoveAxis(at, -1);
        var high = detail?.MoveAxis(at, -1);
        var moved = (low ?? high)!;
        int length = moved.Shape[^1];
        int output = mode == "periodization" ? 2 * length : 2 * length - wavelet.FilterLength + 2;
        int lines = moved.Size / Math.Max(length, 1);
        var lowValues = low is null ? default : low.Contiguous();
        var highValues = high is null ? default : high.Contiguous();
        var result = new T[checked(lines * output)];
        for (int line = 0; line < lines; line++)
        {
            var y = WaveletTransform.Idwt(low is null ? null : lowValues.Slice(line * length, length).ToArray(),
                high is null ? null : highValues.Slice(line * length, length).ToArray(), wavelet, mode);
            y.CopyTo(result, line * output);
        }
        return Back(result, [.. moved.Shape[..^1], output], at);
    }

    static NDArray<T> Back<T>(T[] values, int[] shape, int axis)
    {
        var lastAxis = NDArray<T>.Owning(values, shape);
        return axis == shape.Length - 1 ? lastAxis : lastAxis.MoveAxis(-1, axis).Copy();
    }
}
