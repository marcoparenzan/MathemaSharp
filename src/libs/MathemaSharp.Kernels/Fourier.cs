// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using System.Runtime.InteropServices;

namespace MathemaSharp.Kernels;

/// <summary>Normalisation of a Fourier transform, named as in <c>numpy.fft</c>'s <c>norm</c> argument.</summary>
public enum FourierNorm
{
    /// <summary>No scaling forward, <c>1/n</c> inverse (NumPy default <c>"backward"</c>; MATLAB's convention).</summary>
    Backward,
    /// <summary>Both directions scaled by <c>1/√n</c> (<c>"ortho"</c>).</summary>
    Ortho,
    /// <summary><c>1/n</c> forward, no scaling inverse (<c>"forward"</c>).</summary>
    Forward,
}

/// <summary>One-dimensional discrete Fourier transform, any length, generic over the Generic Math floating-point types. Power-of-two lengths use an
/// iterative radix-2 transform, other lengths Bluestein's algorithm (a convolution of power-of-two length). Twiddle factors come from exact quadrant
/// and octant reduction, so values such as <c>cos(π/2)</c> are exactly zero (as in pocketfft) instead of 6e-17. Transforms are unnormalised;
/// <see cref="Scale{T}"/> gives the factor for a <see cref="FourierNorm"/>. Multi-dimensional transforms, padding and axes are the caller's business:
/// apply <see cref="Transform{T}"/> to each line. The overloads on <see cref="Complex"/>, the double-only complex type of .NET, forward to the
/// generic code with <c>T = double</c> and compute nothing themselves.</summary>
public static class Fourier
{
    /// <summary>cos and sin of 2πk/n as a complex number, with octant symmetry (exact zeros, ones and √½). <paramref name="n"/> must be positive.</summary>
    public static Complex<T> Twiddle<T>(long k, long n) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        if (n <= 0) throw new ArgumentOutOfRangeException(nameof(n));
        long m = ((k % n) + n) % n;
        long four = 4 * m;
        int q = (int)(four / n);
        long r = four - q * n;            // remainder in [0, n): the angle within the quadrant is (π/2)·r/n
        T c, s;
        T quarter = T.Pi / T.CreateChecked(2);
        if (r == 0) { c = T.One; s = T.Zero; }
        else if (2 * r == n) { c = s = T.Sqrt(T.CreateChecked(0.5)); }
        else if (2 * r < n)
        {
            T phi = quarter * (T.CreateChecked(r) / T.CreateChecked(n));
            c = T.Cos(phi); s = T.Sin(phi);
        }
        else
        {
            T phi = quarter * (T.CreateChecked(n - r) / T.CreateChecked(n));
            c = T.Sin(phi); s = T.Cos(phi);
        }
        return q switch
        {
            0 => new Complex<T>(c, s),
            1 => new Complex<T>(-s, c),
            2 => new Complex<T>(-c, -s),
            _ => new Complex<T>(s, -c),
        };
    }

    public static Complex Twiddle(long k, long n)
    {
        var w = Twiddle<double>(k, n);
        return new Complex(w.Real, w.Imaginary);
    }

    static bool IsPow2(int n) => n > 0 && (n & (n - 1)) == 0;

    static Complex<T> Conjugate<T>(Complex<T> z) where T : IFloatingPointIeee754<T>, IMinMaxValue<T> => new(z.Real, -z.Imaginary);

    // The plain product, so that the result does not depend on how a complex type implements its operator.
    static Complex<T> Times<T>(Complex<T> a, Complex<T> b) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
        => new(a.Real * b.Real - a.Imaginary * b.Imaginary, a.Imaginary * b.Real + a.Real * b.Imaginary);

    /// <summary>In-place forward DFT (sign −1) of a power-of-two length.</summary>
    static void Radix2<T>(Span<Complex<T>> x) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        int n = x.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) (x[i], x[j]) = (x[j], x[i]);
        }
        var w = new Complex<T>[Math.Max(n / 2, 1)];
        for (int j = 0; j < n / 2; j++) w[j] = Conjugate(Twiddle<T>(j, n));
        for (int len = 2; len <= n; len <<= 1)
        {
            int half = len / 2, step = n / len;
            for (int i = 0; i < n; i += len)
                for (int j = 0; j < half; j++)
                {
                    var u = x[i + j];
                    var v = Times(x[i + j + half], w[j * step]);
                    x[i + j] = new(u.Real + v.Real, u.Imaginary + v.Imaginary);
                    x[i + j + half] = new(u.Real - v.Real, u.Imaginary - v.Imaginary);
                }
        }
    }

    static void Forward<T>(Span<Complex<T>> x) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        int n = x.Length;
        if (n <= 1) return;
        if (IsPow2(n)) { Radix2(x); return; }
        // Bluestein: X[k] = c[k] · Σ_j (x[j] c[j]) · conj(c[k−j]),  c[j] = exp(−iπj²/n)
        int m = 1;
        while (m < 2 * n - 1) m <<= 1;
        var chirp = new Complex<T>[n];
        for (int k = 0; k < n; k++) chirp[k] = Conjugate(Twiddle<T>((long)k * k % (2L * n), 2L * n));
        var a = new Complex<T>[m];
        var b = new Complex<T>[m];
        for (int k = 0; k < n; k++) a[k] = Times(x[k], chirp[k]);
        b[0] = Conjugate(chirp[0]);
        for (int k = 1; k < n; k++) b[k] = b[m - k] = Conjugate(chirp[k]);
        Radix2<T>(a);
        Radix2<T>(b);
        for (int k = 0; k < m; k++) a[k] = Times(a[k], b[k]);
        // inverse by conjugation
        for (int k = 0; k < m; k++) a[k] = Conjugate(a[k]);
        Radix2<T>(a);
        T length = T.CreateChecked(m);
        for (int k = 0; k < n; k++)
        {
            var y = Times(chirp[k], Conjugate(a[k]));
            x[k] = new(y.Real / length, y.Imaginary / length);
        }
    }

    /// <summary>In-place unnormalised transform: the forward DFT <c>X[k] = Σ x[j]·exp(−2πijk/n)</c>, or with <paramref name="inverse"/> the sum with
    /// the opposite sign (done by conjugating before and after, so it is exactly the forward algorithm). Any length; lengths 0 and 1 are unchanged.</summary>
    public static void Transform<T>(Span<Complex<T>> x, bool inverse) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        if (!inverse) { Forward(x); return; }
        for (int i = 0; i < x.Length; i++) x[i] = Conjugate(x[i]);
        Forward(x);
        for (int i = 0; i < x.Length; i++) x[i] = Conjugate(x[i]);
    }

    public static void Transform(Span<Complex> x, bool inverse) => Transform(AsGeneric(x), inverse);

    /// <summary>Makes <paramref name="x"/>, the transform of real data, exactly Hermitian: the DC term (and the Nyquist term of an even length) is
    /// exactly real, the upper half mirrors the lower, and negative zeros become positive zeros. NumPy computes only half of such a transform with a
    /// real transform, so this is what its output looks like.</summary>
    public static void MakeHermitian<T>(Span<Complex<T>> x) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        int n = x.Length;
        if (n == 0) return;
        x[0] = new(x[0].Real, T.Zero);
        if (n % 2 == 0 && n > 1) x[n / 2] = new(x[n / 2].Real, T.Zero);
        for (int i = 1; i <= (n - 1) / 2; i++)
            x[n - i] = new(x[i].Real, -x[i].Imaginary + T.Zero);
        for (int i = 0; i < n; i++) x[i] = new(x[i].Real, x[i].Imaginary + T.Zero);   // −0.0 → +0.0
    }

    public static void MakeHermitian(Span<Complex> x) => MakeHermitian(AsGeneric(x));

    /// <summary>The factor a transform of length <paramref name="n"/> is multiplied by for <paramref name="norm"/>.</summary>
    public static T Scale<T>(FourierNorm norm, int n, bool inverse) where T : IFloatingPointIeee754<T> => norm switch
    {
        FourierNorm.Backward => inverse ? T.One / T.CreateChecked(n) : T.One,
        FourierNorm.Ortho => T.One / T.Sqrt(T.CreateChecked(n)),
        FourierNorm.Forward => inverse ? T.One : T.One / T.CreateChecked(n),
        _ => throw new ArgumentOutOfRangeException(nameof(norm)),
    };

    public static double Scale(FourierNorm norm, int n, bool inverse) => Scale<double>(norm, n, inverse);

    /// <summary>The real signal of length <c>result.Length</c> whose half spectrum (<c>n/2 + 1</c> coefficients) is <paramref name="half"/>: the
    /// missing upper half is the conjugate mirror, the imaginary parts of the DC and Nyquist terms are dropped, the inverse transform is taken and its
    /// real part multiplied by <paramref name="scale"/> (NumPy <c>irfft</c>).</summary>
    public static void InverseReal<T>(ReadOnlySpan<Complex<T>> half, Span<T> result, T scale) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        int len = result.Length;
        int hl = len / 2 + 1;
        if (len < 1) throw new ArgumentException("The result must hold at least one sample.", nameof(result));
        if (half.Length < hl) throw new ArgumentException("The half spectrum is shorter than n/2 + 1.", nameof(half));
        var line = new Complex<T>[len];
        for (int k = 0; k < hl && k < len; k++) line[k] = half[k];
        line[0] = new(line[0].Real, T.Zero);
        if (len % 2 == 0) line[len / 2] = new(line[len / 2].Real, T.Zero);
        for (int k = hl; k < len; k++) line[k] = Conjugate(line[len - k]);
        Transform<T>(line, true);
        for (int k = 0; k < len; k++) result[k] = line[k].Real * scale;
    }

    public static void InverseReal(ReadOnlySpan<Complex> half, Span<double> result, double scale)
        => InverseReal<double>(MemoryMarshal.Cast<Complex, Complex<double>>(half), result, scale);

    // Complex and Complex<double> are both a real part followed by an imaginary part.
    static Span<Complex<double>> AsGeneric(Span<Complex> x) => MemoryMarshal.Cast<Complex, Complex<double>>(x);

    /// <summary>The sample frequencies of a transform of length <c>result.Length</c> with sample spacing <paramref name="spacing"/>:
    /// <c>0, 1, …, ⌈n/2⌉−1, −⌊n/2⌋, …, −1</c> divided by <c>n·spacing</c> (NumPy <c>fftfreq</c>).</summary>
    public static void Frequencies<T>(Span<T> result, T spacing) where T : IFloatingPointIeee754<T>
    {
        int n = result.Length;
        if (n <= 0) throw new ArgumentException("n should be greater than 0.", nameof(result));
        T val = T.One / (T.CreateChecked(n) * spacing);
        int pos = (n - 1) / 2 + 1;
        for (int i = 0; i < pos; i++) result[i] = T.CreateChecked(i) * val;
        for (int i = pos; i < n; i++) result[i] = T.CreateChecked(-(n / 2) + (i - pos)) * val;
    }

    /// <summary>The non-negative sample frequencies of a real transform: <c>result.Length</c> must be <c>n/2 + 1</c> for the transform length n;
    /// <c>0, 1, …</c> divided by <c>n·spacing</c> (NumPy <c>rfftfreq</c>).</summary>
    public static void RealFrequencies<T>(Span<T> result, int n, T spacing) where T : IFloatingPointIeee754<T>
    {
        if (n <= 0) throw new ArgumentOutOfRangeException(nameof(n));
        if (result.Length != n / 2 + 1) throw new ArgumentException("The result must hold n/2 + 1 frequencies.", nameof(result));
        T val = T.One / (T.CreateChecked(n) * spacing);
        for (int i = 0; i < result.Length; i++) result[i] = T.CreateChecked(i) * val;
    }
}
