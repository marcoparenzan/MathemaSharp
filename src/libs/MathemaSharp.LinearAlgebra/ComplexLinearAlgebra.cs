// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;

namespace MathemaSharp.LinearAlgebra;

/// <summary>Dense complex linear algebra on flat row-major matrices, the counterpart of <see cref="DenseLinearAlgebra"/> and
/// <see cref="HouseholderQr"/> for <see cref="Complex{T}"/>: LU and the solutions, inverse and determinant built on it, Householder QR with
/// least squares, and the singular values. Pivots and signs follow LAPACK (<c>zgetf2</c>, <c>zgeqr2</c>).</summary>
public static class ComplexLinearAlgebra
{
    private static T Eps<T>() where T : IFloatingPointIeee754<T> => T.BitIncrement(T.One) - T.One;

    private static T Abs<T>(Complex<T> z) where T : IFloatingPointIeee754<T>, IMinMaxValue<T> => T.Hypot(z.Real, z.Imaginary);

    // LAPACK chooses pivots with |Re| + |Im|, not with the modulus.
    private static T PivotSize<T>(Complex<T> z) where T : IFloatingPointIeee754<T>, IMinMaxValue<T> => T.Abs(z.Real) + T.Abs(z.Imaginary);

    private static Complex<T> Scale<T>(Complex<T> z, T factor) where T : IFloatingPointIeee754<T>, IMinMaxValue<T> => new(z.Real * factor, z.Imaginary * factor);

    private static Complex<T> Conj<T>(Complex<T> z) where T : IFloatingPointIeee754<T>, IMinMaxValue<T> => new(z.Real, -z.Imaginary);

    /// <summary>LU with partial pivoting, in place: L below the diagonal (its unit diagonal implicit), U on and above it. Step <c>j</c> exchanged
    /// rows <c>j</c> and <c>pivots[j]</c>. Returns whether a pivot is zero to working precision (n·ε·max|a|); the factorisation is completed anyway.</summary>
    public static bool Lu<T>(Span<Complex<T>> a, int n, Span<int> pivots) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        CheckSquare(a.Length, n);
        if (pivots.Length < n) throw new ArgumentException("pivots is shorter than n.", nameof(pivots));
        T largest = T.Zero;
        foreach (var z in a) largest = T.Max(largest, Abs(z));
        T tolerance = largest * T.CreateTruncating(n) * Eps<T>();
        bool singular = false;
        for (int j = 0; j < n; j++)
        {
            int p = j;
            for (int i = j + 1; i < n; i++)
                if (PivotSize(a[i * n + j]) > PivotSize(a[p * n + j])) p = i;
            pivots[j] = p;
            if (p != j)
                for (int k = 0; k < n; k++) (a[j * n + k], a[p * n + k]) = (a[p * n + k], a[j * n + k]);
            var pivot = a[j * n + j];
            if (Abs(pivot) <= tolerance) singular = true;
            if (pivot == Complex<T>.Zero) continue;
            for (int i = j + 1; i < n; i++)
            {
                var l = a[i * n + j] /= pivot;
                if (l == Complex<T>.Zero) continue;
                for (int k = j + 1; k < n; k++) a[i * n + k] -= l * a[j * n + k];
            }
        }
        return singular;
    }

    /// <summary>Solves with the result of <see cref="Lu{T}"/>, in place on <paramref name="b"/> (n × <paramref name="columns"/>).</summary>
    public static void LuSolve<T>(ReadOnlySpan<Complex<T>> lu, int n, ReadOnlySpan<int> pivots, Span<Complex<T>> b, int columns)
        where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        CheckSquare(lu.Length, n);
        if (b.Length != (long)n * columns) throw new ArgumentException("b must hold n × columns elements.", nameof(b));
        for (int j = 0; j < n; j++)
            if (pivots[j] != j)
                for (int c = 0; c < columns; c++)
                    (b[j * columns + c], b[pivots[j] * columns + c]) = (b[pivots[j] * columns + c], b[j * columns + c]);
        for (int i = 0; i < n; i++)
            for (int k = 0; k < i; k++)
                for (int c = 0; c < columns; c++) b[i * columns + c] -= lu[i * n + k] * b[k * columns + c];
        for (int i = n - 1; i >= 0; i--)
            for (int c = 0; c < columns; c++)
            {
                var s = b[i * columns + c];
                for (int k = i + 1; k < n; k++) s -= lu[i * n + k] * b[k * columns + c];
                b[i * columns + c] = s / lu[i * n + i];
            }
    }

    /// <summary>Determinant, from the LU factorisation. 1 for the empty matrix.</summary>
    public static Complex<T> Determinant<T>(ReadOnlySpan<Complex<T>> a, int n) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        CheckSquare(a.Length, n);
        var lu = a.ToArray();
        var pivots = new int[n];
        Lu<T>(lu, n, pivots);
        var result = Complex<T>.One;
        for (int i = 0; i < n; i++)
        {
            result *= lu[i * n + i];
            if (pivots[i] != i) result = -result;
        }
        return result;
    }

    /// <summary>Householder QR in place: R on and above the diagonal, with a real diagonal; the reflectors below it (leading 1 implicit) and their
    /// coefficients in <paramref name="tau"/>, of length min(m, n). Q is the product of I − τ·v·vᴴ.</summary>
    public static void QrFactor<T>(Span<Complex<T>> a, int m, int n, Span<Complex<T>> tau) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        CheckQr(a.Length, m, n, tau.Length);
        for (int k = 0; k < Math.Min(m, n); k++)
        {
            tau[k] = Complex<T>.Zero;
            T below = T.Zero;
            for (int i = k + 1; i < m; i++) below = T.Hypot(below, Abs(a[i * n + k]));
            var alpha = a[k * n + k];
            if (below == T.Zero && alpha.Imaginary == T.Zero) continue;
            T beta = T.Hypot(Abs(alpha), below);
            if (alpha.Real >= T.Zero) beta = -beta;
            var realBeta = new Complex<T>(beta, T.Zero);
            tau[k] = Scale(realBeta - alpha, T.One / beta);
            var scale = Complex<T>.One / (alpha - realBeta);
            for (int i = k + 1; i < m; i++) a[i * n + k] *= scale;
            a[k * n + k] = realBeta;
            for (int j = k + 1; j < n; j++)
            {
                var s = a[k * n + j];
                for (int i = k + 1; i < m; i++) s += Conj(a[i * n + k]) * a[i * n + j];
                s *= Conj(tau[k]);
                a[k * n + j] -= s;
                for (int i = k + 1; i < m; i++) a[i * n + j] -= a[i * n + k] * s;
            }
        }
    }

    /// <summary>Replaces the m × <paramref name="columns"/> matrix <paramref name="b"/> with Q·b, or with Qᴴ·b when <paramref name="conjugateTranspose"/>.</summary>
    public static void ApplyQ<T>(ReadOnlySpan<Complex<T>> factored, int m, int n, ReadOnlySpan<Complex<T>> tau, Span<Complex<T>> b, int columns, bool conjugateTranspose)
        where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        CheckQr(factored.Length, m, n, tau.Length);
        if (b.Length < (long)m * columns) throw new ArgumentException("b is shorter than m × columns.", nameof(b));
        int count = Math.Min(m, n);
        for (int step = 0; step < count; step++)
        {
            int k = conjugateTranspose ? step : count - 1 - step;
            if (tau[k] == Complex<T>.Zero) continue;
            var t = conjugateTranspose ? Conj(tau[k]) : tau[k];
            for (int c = 0; c < columns; c++)
            {
                var s = b[k * columns + c];
                for (int i = k + 1; i < m; i++) s += Conj(factored[i * n + k]) * b[i * columns + c];
                s *= t;
                b[k * columns + c] -= s;
                for (int i = k + 1; i < m; i++) b[i * columns + c] -= factored[i * n + k] * s;
            }
        }
    }

    /// <summary>Solves a·x = b for m × n and several right-hand sides by QR: least squares when m ≥ n, least norm when m &lt; n. Rank
    /// deficiency is not detected. Returns the n × <paramref name="columns"/> matrix x.</summary>
    public static Complex<T>[] LeastSquares<T>(ReadOnlySpan<Complex<T>> a, int m, int n, ReadOnlySpan<Complex<T>> b, int columns)
        where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        if (a.Length != (long)m * n) throw new ArgumentException("a must hold m × n elements.", nameof(a));
        if (b.Length != (long)m * columns) throw new ArgumentException("b must hold m × columns elements.", nameof(b));
        var x = new Complex<T>[checked(n * columns)];
        var tau = new Complex<T>[Math.Min(m, n)];
        if (m >= n)
        {
            var qr = a.ToArray();
            QrFactor<T>(qr, m, n, tau);
            var y = b.ToArray();
            ApplyQ<T>(qr, m, n, tau, y, columns, conjugateTranspose: true);
            for (int c = 0; c < columns; c++)
                for (int k = n - 1; k >= 0; k--)
                {
                    var s = y[k * columns + c];
                    for (int j = k + 1; j < n; j++) s -= qr[k * n + j] * x[j * columns + c];
                    x[k * columns + c] = s / qr[k * n + k];
                }
            return x;
        }
        // least norm: aᴴ = QR, so x = Q·[R⁻ᴴ b; 0]
        var adjoint = new Complex<T>[checked(n * m)];
        for (int i = 0; i < m; i++)
            for (int j = 0; j < n; j++) adjoint[j * m + i] = Conj(a[i * n + j]);
        QrFactor<T>(adjoint, n, m, tau);
        for (int c = 0; c < columns; c++)
            for (int k = 0; k < m; k++)
            {
                var s = b[k * columns + c];
                for (int j = 0; j < k; j++) s -= Conj(adjoint[j * m + k]) * x[j * columns + c];
                x[k * columns + c] = s / Conj(adjoint[k * m + k]);
            }
        ApplyQ<T>(adjoint, n, m, tau, x, columns, conjugateTranspose: false);
        return x;
    }

    /// <summary>Thin singular value decomposition a = U·diag(s)·Vᴴ of an m × n matrix with m ≥ n, by one-sided Jacobi rotations: U is m × n, V is
    /// n × n, the singular values are real and descending. The column of U of a zero singular value is zero.</summary>
    public static (Complex<T>[] U, T[] S, Complex<T>[] V) ThinSvd<T>(ReadOnlySpan<Complex<T>> a, int m, int n) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        if (m < n) throw new ArgumentException("ThinSvd needs m ≥ n: pass the conjugate transpose.", nameof(m));
        if (a.Length != (long)m * n) throw new ArgumentException("a must hold m × n elements.", nameof(a));
        var u = a.ToArray();
        var v = new Complex<T>[n * n];
        for (int i = 0; i < n; i++) v[i * n + i] = Complex<T>.One;
        T skip = T.CreateTruncating(4) * Eps<T>(), two = T.CreateTruncating(2);
        for (int sweep = 0; sweep < 60; sweep++)
        {
            bool rotated = false;
            for (int p = 0; p < n - 1; p++)
                for (int q = p + 1; q < n; q++)
                {
                    T alpha = T.Zero, beta = T.Zero;
                    var inner = Complex<T>.Zero;
                    for (int i = 0; i < m; i++)
                    {
                        Complex<T> up = u[i * n + p], uq = u[i * n + q];
                        alpha += up.Real * up.Real + up.Imaginary * up.Imaginary;
                        beta += uq.Real * uq.Real + uq.Imaginary * uq.Imaginary;
                        inner += Conj(up) * uq;
                    }
                    T gamma = Abs(inner);
                    if (gamma == T.Zero || gamma <= skip * T.Sqrt(alpha) * T.Sqrt(beta)) continue;
                    rotated = true;
                    // Removing the phase of the inner product from column q leaves the real rotation.
                    var phase = Scale(Conj(inner), T.One / gamma);
                    T zeta = (beta - alpha) / (two * gamma);
                    T t = (zeta < T.Zero ? -T.One : T.One) / (T.Abs(zeta) + T.Hypot(T.One, zeta));
                    T c = T.One / T.Hypot(T.One, t), s = c * t;
                    Rotate(u, m, n, p, q, phase, c, s);
                    Rotate(v, n, n, p, q, phase, c, s);
                }
            if (!rotated) break;
        }
        var values = new T[n];
        for (int j = 0; j < n; j++)
            for (int i = 0; i < m; i++) values[j] = T.Hypot(values[j], Abs(u[i * n + j]));
        var order = Enumerable.Range(0, n).OrderByDescending(j => values[j]).ToArray();
        var us = new Complex<T>[m * n];
        var vs = new Complex<T>[n * n];
        var sorted = new T[n];
        for (int k = 0; k < n; k++)
        {
            int j = order[k];
            sorted[k] = values[j];
            if (values[j] > T.Zero)
                for (int i = 0; i < m; i++) us[i * n + k] = Scale(u[i * n + j], T.One / values[j]);
            for (int i = 0; i < n; i++) vs[i * n + k] = v[i * n + j];
        }
        return (us, sorted, vs);
    }

    private static void Rotate<T>(Complex<T>[] a, int rows, int n, int p, int q, Complex<T> phase, T c, T s) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        for (int i = 0; i < rows; i++)
        {
            Complex<T> x = a[i * n + p], y = a[i * n + q] * phase;
            a[i * n + p] = Scale(x, c) - Scale(y, s);
            a[i * n + q] = Scale(x, s) + Scale(y, c);
        }
    }

    private static void CheckSquare(int length, int n)
    {
        if (n < 0 || length != (long)n * n) throw new ArgumentException("The matrix must hold n × n elements.");
    }

    private static void CheckQr(int length, int m, int n, int tau)
    {
        if (m < 0 || n < 0 || length < (long)m * n) throw new ArgumentException("The matrix is shorter than m × n.");
        if (tau < Math.Min(m, n)) throw new ArgumentException("tau is shorter than min(m, n).");
    }
}
