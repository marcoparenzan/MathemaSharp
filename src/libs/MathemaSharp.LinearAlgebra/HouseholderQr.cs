// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;

namespace MathemaSharp.LinearAlgebra;

/// <summary>Householder QR of a row-major m × n matrix, with the sign conventions of LAPACK (<c>dgeqr2</c>), and the solutions built on it.
/// Nothing here detects rank deficiency: see <see cref="MatrixAlgebra.LeastSquares{T}"/> for a solver that does.</summary>
public static class HouseholderQr
{
    /// <summary>Factorises in place: R on and above the diagonal, the reflectors below it (their leading 1 implicit), and their
    /// coefficients in <paramref name="tau"/>, of length min(m, n). A column with nothing below the diagonal is left as it is (τ = 0).</summary>
    public static void Factor<T>(Span<T> a, int m, int n, Span<T> tau) where T : IFloatingPointIeee754<T>
    {
        Check(a.Length, m, n, tau.Length);
        for (int k = 0; k < Math.Min(m, n); k++)
        {
            tau[k] = T.Zero;
            T below = T.Zero;
            for (int i = k + 1; i < m; i++) below = T.Hypot(below, a[i * n + k]);
            if (below == T.Zero) continue;
            T alpha = a[k * n + k];
            T beta = T.Hypot(alpha, below);
            if (alpha >= T.Zero) beta = -beta;
            tau[k] = (beta - alpha) / beta;
            T scale = T.One / (alpha - beta);
            for (int i = k + 1; i < m; i++) a[i * n + k] *= scale;
            a[k * n + k] = beta;
            for (int j = k + 1; j < n; j++)
            {
                T s = a[k * n + j];
                for (int i = k + 1; i < m; i++) s += a[i * n + k] * a[i * n + j];
                s *= tau[k];
                a[k * n + j] -= s;
                for (int i = k + 1; i < m; i++) a[i * n + j] -= s * a[i * n + k];
            }
        }
    }

    /// <summary>Replaces the m × <paramref name="columns"/> matrix <paramref name="b"/> with Q·b, or with Qᵀ·b when <paramref name="transpose"/>.</summary>
    public static void ApplyQ<T>(ReadOnlySpan<T> factored, int m, int n, ReadOnlySpan<T> tau, Span<T> b, int columns, bool transpose)
        where T : IFloatingPointIeee754<T>
    {
        Check(factored.Length, m, n, tau.Length);
        if (b.Length < (long)m * columns) throw new ArgumentException("b is shorter than m × columns.", nameof(b));
        int count = Math.Min(m, n);
        for (int step = 0; step < count; step++)
        {
            int k = transpose ? step : count - 1 - step;
            if (tau[k] == T.Zero) continue;
            for (int c = 0; c < columns; c++)
            {
                T s = b[k * columns + c];
                for (int i = k + 1; i < m; i++) s += factored[i * n + k] * b[i * columns + c];
                s *= tau[k];
                b[k * columns + c] -= s;
                for (int i = k + 1; i < m; i++) b[i * columns + c] -= s * factored[i * n + k];
            }
        }
    }

    /// <summary>Solves a·x = b for m × n and several right-hand sides (m × <paramref name="columns"/>): the least-squares solution when
    /// m ≥ n, the solution of least norm when m &lt; n. Returns the n × columns matrix x.</summary>
    public static T[] Solve<T>(ReadOnlySpan<T> a, int m, int n, ReadOnlySpan<T> b, int columns) where T : IFloatingPointIeee754<T>
    {
        if (a.Length != (long)m * n) throw new ArgumentException("a must hold m × n elements.", nameof(a));
        if (b.Length != (long)m * columns) throw new ArgumentException("b must hold m × columns elements.", nameof(b));
        var x = new T[checked(n * columns)];
        var tau = new T[Math.Min(m, n)];
        if (m >= n)
        {
            var qr = a.ToArray();
            Factor<T>(qr, m, n, tau);
            var y = b.ToArray();
            ApplyQ<T>(qr, m, n, tau, y, columns, transpose: true);
            for (int c = 0; c < columns; c++)
                for (int k = n - 1; k >= 0; k--)
                {
                    T s = y[k * columns + c];
                    for (int j = k + 1; j < n; j++) s -= qr[k * n + j] * x[j * columns + c];
                    x[k * columns + c] = s / qr[k * n + k];
                }
            return x;
        }
        // least norm: aᵀ = QR, so x = Q·[R⁻ᵀ b; 0]
        var transposed = new T[checked(n * m)];
        for (int i = 0; i < m; i++)
            for (int j = 0; j < n; j++) transposed[j * m + i] = a[i * n + j];
        Factor<T>(transposed, n, m, tau);
        for (int c = 0; c < columns; c++)
            for (int k = 0; k < m; k++)
            {
                T s = b[k * columns + c];
                for (int j = 0; j < k; j++) s -= transposed[j * m + k] * x[j * columns + c];
                x[k * columns + c] = s / transposed[k * m + k];
            }
        ApplyQ<T>(transposed, n, m, tau, x, columns, transpose: false);
        return x;
    }

    static void Check(int length, int m, int n, int tau)
    {
        if (m < 0 || n < 0 || length < (long)m * n) throw new ArgumentException("The matrix is shorter than m × n.");
        if (tau < Math.Min(m, n)) throw new ArgumentException("tau is shorter than min(m, n).");
    }
}
