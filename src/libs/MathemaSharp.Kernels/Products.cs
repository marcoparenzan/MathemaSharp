// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace MathemaSharp.Kernels;

/// <summary>Matrix products and the statistics built on them (covariance, correlation) over contiguous row-major buffers.</summary>
public static class Products
{
    /// <summary>The matrix product <c>c = a · b</c> of an <paramref name="m"/> × <paramref name="k"/> matrix and a <paramref name="k"/> × <paramref name="n"/> matrix,
    /// all row-major and contiguous. Each element is accumulated left to right over <c>k</c> starting from zero (<c>c[i,j] += a[i,p]·b[p,j]</c>, <c>p</c> ascending),
    /// in the element type's own arithmetic: no blocking, no pairwise grouping, no wider accumulator. A BLAS routine groups the sums differently, so results can differ
    /// in the last bits from a BLAS-based <c>matmul</c>. <paramref name="c"/> is overwritten and must not overlap the inputs.
    /// For <c>float</c> and <c>double</c> the loop over the columns is vectorised (several columns at once, a multiplication then an addition,
    /// never a fused multiply-add), which changes the speed and not the result.</summary>
    public static void MatMul<T>(ReadOnlySpan<T> a, ReadOnlySpan<T> b, Span<T> c, int m, int k, int n) where T : INumberBase<T>
    {
        if (m < 0 || k < 0 || n < 0) throw new ArgumentOutOfRangeException(nameof(m), "Dimensions must not be negative.");
        long am = (long)m * k, bm = (long)k * n, cm = (long)m * n;
        if (a.Length < am) throw new ArgumentException("a is shorter than m × k.", nameof(a));
        if (b.Length < bm) throw new ArgumentException("b is shorter than k × n.", nameof(b));
        if (c.Length < cm) throw new ArgumentException("c is shorter than m × n.", nameof(c));
        if (cm > 0 && (c.Overlaps(a) || c.Overlaps(b))) throw new ArgumentException("c must not overlap the inputs.", nameof(c));
        c.Slice(0, (int)cm).Clear();
        for (int i = 0; i < m; i++)
        {
            int crow = i * n;
            for (int p = 0; p < k; p++)
            {
                AddScaled(a[i * k + p], b.Slice(p * n, n), c.Slice(crow, n));
            }
        }
    }

    /// <summary><see cref="MatMul{T}"/> with the rows of the result shared among threads. Each row is computed by one thread exactly as in the
    /// sequential routine, so the result has the same bits. Worth it from some hundreds of thousands of multiplications.</summary>
    public static void MatMulParallel<T>(T[] a, T[] b, T[] c, int m, int k, int n, int maxDegreeOfParallelism = -1) where T : INumberBase<T>
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        ArgumentNullException.ThrowIfNull(c);
        if (m < 0 || k < 0 || n < 0) throw new ArgumentOutOfRangeException(nameof(m), "Dimensions must not be negative.");
        if (a.Length < (long)m * k) throw new ArgumentException("a is shorter than m × k.", nameof(a));
        if (b.Length < (long)k * n) throw new ArgumentException("b is shorter than k × n.", nameof(b));
        if (c.Length < (long)m * n) throw new ArgumentException("c is shorter than m × n.", nameof(c));
        if (ReferenceEquals(c, a) || ReferenceEquals(c, b)) throw new ArgumentException("c must not be one of the inputs.", nameof(c));
        Parallel.For(0, m, new ParallelOptions { MaxDegreeOfParallelism = maxDegreeOfParallelism },
            i => MatMul<T>(a.AsSpan(i * k, k), b, c.AsSpan(i * n, n), 1, k, n));
    }

    /// <summary><c>c += a · bᵀ</c> for <paramref name="a"/> <paramref name="m"/> × <paramref name="n"/>, <paramref name="b"/> <paramref name="k"/> × <paramref name="n"/> and
    /// <paramref name="c"/> <paramref name="m"/> × <paramref name="k"/>: what a matrix product gives back to its left operand. The terms of each element are added in the order of
    /// <c>n</c>, so into a zero <paramref name="c"/> the bits are those of <see cref="MatMul{T}"/> with the transpose of <paramref name="b"/>. The transpose lives in a pooled
    /// buffer: nothing is allocated. <paramref name="c"/> must not overlap the inputs.</summary>
    public static void AddMatMulTransposedRight<T>(ReadOnlySpan<T> a, ReadOnlySpan<T> b, Span<T> c, int m, int n, int k) where T : INumberBase<T>
    {
        CheckAdd(a, (long)m * n, b, (long)k * n, c, (long)m * k, m, n, k);
        if ((long)m * n * k == 0) return;
        var rented = ArrayPool<T>.Shared.Rent(checked(n * k));
        for (int p = 0; p < k; p++)
            for (int j = 0; j < n; j++) rented[j * k + p] = b[p * n + j];
        for (int i = 0; i < m; i++)
            for (int j = 0; j < n; j++)
                AddScaled(a[i * n + j], rented.AsSpan(j * k, k), c.Slice(i * k, k));
        ArrayPool<T>.Shared.Return(rented, RuntimeHelpers.IsReferenceOrContainsReferences<T>());
    }

    /// <summary><c>c += aᵀ · b</c> for <paramref name="a"/> <paramref name="m"/> × <paramref name="k"/>, <paramref name="b"/> <paramref name="m"/> × <paramref name="n"/> and
    /// <paramref name="c"/> <paramref name="k"/> × <paramref name="n"/>: what a matrix product gives back to its right operand. The terms of each element are added in the order
    /// of <c>m</c>. Nothing is allocated. <paramref name="c"/> must not overlap the inputs.</summary>
    public static void AddMatMulTransposedLeft<T>(ReadOnlySpan<T> a, ReadOnlySpan<T> b, Span<T> c, int m, int k, int n) where T : INumberBase<T>
    {
        CheckAdd(a, (long)m * k, b, (long)m * n, c, (long)k * n, m, k, n);
        for (int i = 0; i < m; i++)
            for (int p = 0; p < k; p++)
                AddScaled(a[i * k + p], b.Slice(i * n, n), c.Slice(p * n, n));
    }

    static void CheckAdd<T>(ReadOnlySpan<T> a, long al, ReadOnlySpan<T> b, long bl, Span<T> c, long cl, int x, int y, int z)
    {
        if (x < 0 || y < 0 || z < 0) throw new ArgumentOutOfRangeException(nameof(x), "Dimensions must not be negative.");
        if (a.Length < al) throw new ArgumentException("a is shorter than its dimensions.", nameof(a));
        if (b.Length < bl) throw new ArgumentException("b is shorter than its dimensions.", nameof(b));
        if (c.Length < cl) throw new ArgumentException("c is shorter than its dimensions.", nameof(c));
        if (cl > 0 && (c.Overlaps(a) || c.Overlaps(b))) throw new ArgumentException("c must not overlap the inputs.", nameof(c));
    }

    /// <summary>y ← y + s·x.</summary>
    static void AddScaled<T>(T s, ReadOnlySpan<T> x, Span<T> y) where T : INumberBase<T>
    {
        int j = 0;
        if (Vector.IsHardwareAccelerated && (typeof(T) == typeof(float) || typeof(T) == typeof(double)))
        {
            var scale = new Vector<T>(s);
            for (; j <= x.Length - Vector<T>.Count; j += Vector<T>.Count)
                (new Vector<T>(y[j..]) + scale * new Vector<T>(x[j..])).CopyTo(y[j..]);
        }
        for (; j < y.Length; j++) y[j] += s * x[j];
    }

    /// <summary>Covariance matrix of <paramref name="variables"/> variables observed <paramref name="observations"/> times; <paramref name="x"/> holds one variable per row
    /// (row-major, <c>variables × observations</c>) and <paramref name="cov"/> receives <c>variables × variables</c>. As NumPy's <c>cov</c>: each row's mean (summed pairwise),
    /// the centred rows, their product with the transpose (see <see cref="MatMul{T}"/>), then multiplied by the reciprocal of <c>max(observations − ddof, 0)</c> computed in
    /// double (an empty denominator gives infinity, and NaN where the sum is zero). <paramref name="meanSum"/> says how the means are summed: pairwise when the observations of a
    /// variable are adjacent in memory in the array the caller means (the default), <see cref="SumMethod.SequentialFromFirst"/> when they are not, as NumPy does for the transpose of a C array.
    /// Allocates the centred copy and its transpose.</summary>
    public static void Covariance<T>(ReadOnlySpan<T> x, int variables, int observations, Span<T> cov, int ddof, SumMethod meanSum = SumMethod.Pairwise) where T : IFloatingPointIeee754<T>
    {
        if (variables < 0 || observations < 0) throw new ArgumentOutOfRangeException(nameof(variables));
        if (x.Length < (long)variables * observations) throw new ArgumentException("x is shorter than variables × observations.", nameof(x));
        if (cov.Length < (long)variables * variables) throw new ArgumentException("cov is shorter than variables × variables.", nameof(cov));
        var means = new T[variables];
        Reductions.Mean<T>(x, new Lane(observations, 1, variables), means, NanPolicy.Propagate, meanSum);
        var centred = new T[variables * observations];
        var transposed = new T[variables * observations];
        for (int v = 0; v < variables; v++)
            for (int i = 0; i < observations; i++)
            {
                T d = x[v * observations + i] - means[v];
                centred[v * observations + i] = d;
                transposed[i * variables + v] = d;
            }
        MatMul<T>(centred, transposed, cov, variables, observations, variables);
        T reciprocal = T.CreateChecked(1.0 / Math.Max(observations - ddof, 0.0));
        for (int i = 0; i < variables * variables; i++) cov[i] *= reciprocal;
    }

    /// <summary>Correlation matrix from a covariance matrix (<paramref name="variables"/> × <paramref name="variables"/>, row-major): each element divided by the square roots of the
    /// two diagonal entries (first by the row's, then by the column's, as NumPy's <c>corrcoef</c> does), then clipped to [−1, 1]; NaN stays NaN.</summary>
    public static void Correlation<T>(ReadOnlySpan<T> cov, int variables, Span<T> corr) where T : IFloatingPointIeee754<T>
    {
        if (cov.Length < (long)variables * variables) throw new ArgumentException("cov is shorter than variables × variables.", nameof(cov));
        if (corr.Length < (long)variables * variables) throw new ArgumentException("corr is shorter than variables × variables.", nameof(corr));
        var std = new T[variables];
        for (int i = 0; i < variables; i++) std[i] = T.Sqrt(cov[i * variables + i]);
        T minusOne = -T.One;
        for (int i = 0; i < variables; i++)
            for (int j = 0; j < variables; j++)
            {
                T v = cov[i * variables + j] / std[i] / std[j];
                corr[i * variables + j] = v < minusOne ? minusOne : v > T.One ? T.One : v;
            }
    }
}
