using System.Numerics;

namespace MathemaSharp.LinearAlgebra;

/// <summary>
/// General (non-symmetric) eigenvalue problem for real or complex square matrices, numpy's <c>linalg.eig</c> / <c>eigvals</c>. Moved from NDSharp on 2026-11-06 unchanged. Throws <see cref="InvalidOperationException"/> when the QR iteration does not converge.
/// <para>Method: diagonal scaling (balancing), reduction to upper Hessenberg form by Householder reflectors, then the shifted QR
/// algorithm in complex arithmetic (Wilkinson shift, implicit single-shift bulge chase, deflation) to the complex Schur form
/// A = Z T Z^H. Eigenvalues are the diagonal of T; eigenvectors come from back-substitution on the triangular T, multiplied by Z.
/// Working in complex arithmetic handles complex-conjugate pairs of real matrices without the double-shift bookkeeping of the
/// real algorithm; real input is cleaned up afterwards so that real eigenvalues come back exactly real.</para>
/// </summary>
public static class GeneralEigen
{
    /// <summary>For <c>System.Numerics.Complex</c>, the complex type of .NET that exists for <c>double</c> only: converts and calls the generic member.</summary>
    public static (Complex[] w, Complex[]? v) Solve(Complex[] a0, int n, bool vectors, bool realInput)
    {
        var (w, v) = Solve<double>(Array.ConvertAll(a0, z => new Complex<double>(z.Real, z.Imaginary)), n, vectors, realInput);
        static Complex[] Back(Complex<double>[] values) => Array.ConvertAll(values, z => new Complex(z.Real, z.Imaginary));
        return (Back(w), v is null ? null : Back(v));
    }

    // The machine epsilon of the type, and a constant of the algorithm in it.
    static T Eps<T>() where T : IFloatingPointIeee754<T> => T.BitIncrement(T.One) - T.One;
    static T K<T>(double value) where T : IFloatingPointIeee754<T> => T.CreateChecked(value);

    /// <summary>Eigen-decomposition of one n×n matrix given row-major. <paramref name="vectors"/> false skips the eigenvectors.</summary>
    public static (Complex<T>[] w, Complex<T>[]? v) Solve<T>(Complex<T>[] a0, int n, bool vectors, bool realInput)
        where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        var w = new Complex<T>[n];
        if (n == 0) return (w, vectors ? Array.Empty<Complex<T>>() : null);
        if (n == 1)
        {
            w[0] = a0[0];
            return (w, vectors ? new[] { Complex<T>.One } : null);
        }

        T anorm = T.Zero;
        foreach (var x in a0) anorm += x.Real * x.Real + x.Imaginary * x.Imaginary;
        anorm = T.Sqrt(anorm);
        if (anorm == T.Zero)
        {
            // the zero matrix: every eigenvalue is 0 and the unit vectors are eigenvectors
            if (!vectors) return (w, null);
            var id = new Complex<T>[n * n];
            for (int i = 0; i < n; i++) id[i * n + i] = Complex<T>.One;
            return (w, id);
        }

        var h = (Complex<T>[])a0.Clone();
        var d = new T[n];
        Balance(h, n, d);

        Complex<T>[]? z = null;
        if (vectors)
        {
            z = new Complex<T>[n * n];
            for (int i = 0; i < n; i++) z[i * n + i] = Complex<T>.One;
        }
        Hessenberg(h, n, z);
        if (!Schur(h, n, z, anorm))
            throw new InvalidOperationException("Eigenvalues did not converge");

        for (int i = 0; i < n; i++) w[i] = h[i * n + i];

        Complex<T>[]? v = null;
        if (vectors) v = Eigenvectors(h, z!, n, d, anorm);

        if (realInput) CleanReal(w, v, n, anorm);
        return (w, v);
    }

    // ---------------------------------------------------------------- balancing
    // Parlett-Reinsch scaling with powers of two (exact in floating point): A' = D^-1 A D, d = diag(D).
    static void Balance<T>(Complex<T>[] a, int n, T[] d) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        Array.Fill(d, T.One);
        T radix = K<T>(2), sqrdx = radix * radix, enough = K<T>(0.95);
        bool done = false;
        while (!done)
        {
            done = true;
            for (int i = 0; i < n; i++)
            {
                T c = T.Zero, r = T.Zero;
                for (int j = 0; j < n; j++)
                {
                    if (j == i) continue;
                    c += Complex<T>.Abs(a[j * n + i]);
                    r += Complex<T>.Abs(a[i * n + j]);
                }
                if (c == T.Zero || r == T.Zero) continue;
                T g = r / radix, f = T.One, s = c + r;
                while (c < g) { f *= radix; c *= sqrdx; }
                g = r * radix;
                while (c > g) { f /= radix; c /= sqrdx; }
                if ((c + r) / f < enough * s)
                {
                    done = false;
                    T gi = T.One / f;
                    d[i] *= f;
                    for (int j = 0; j < n; j++) a[i * n + j] *= gi;     // row i / f
                    for (int j = 0; j < n; j++) a[j * n + i] *= f;      // column i * f
                }
            }
        }
    }

    // ---------------------------------------------------------------- Hessenberg reduction
    static void Hessenberg<T>(Complex<T>[] a, int n, Complex<T>[]? z) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        var v = new Complex<T>[n];
        for (int k = 0; k < n - 2; k++)
        {
            int m = n - k - 1;                                   // length of the column below the diagonal
            T alpha = T.Zero;
            for (int i = 0; i < m; i++) alpha += a[(k + 1 + i) * n + k].Real * a[(k + 1 + i) * n + k].Real + a[(k + 1 + i) * n + k].Imaginary * a[(k + 1 + i) * n + k].Imaginary;
            alpha = T.Sqrt(alpha);
            // only the entries below the first subdiagonal need annihilating
            T below = T.Zero;
            for (int i = 1; i < m; i++) below += a[(k + 1 + i) * n + k].Real * a[(k + 1 + i) * n + k].Real + a[(k + 1 + i) * n + k].Imaginary * a[(k + 1 + i) * n + k].Imaginary;
            if (below == T.Zero) continue;

            Complex<T> x0 = a[(k + 1) * n + k];
            Complex<T> phase = x0 == Complex<T>.Zero ? Complex<T>.One : x0 / Complex<T>.Abs(x0);
            for (int i = 0; i < m; i++) v[i] = a[(k + 1 + i) * n + k];
            v[0] += phase * alpha;
            T vv = T.Zero;
            for (int i = 0; i < m; i++) vv += v[i].Real * v[i].Real + v[i].Imaginary * v[i].Imaginary;
            if (vv == T.Zero) continue;
            T beta = K<T>(2) / vv;

            // left: A[k+1.., k..] -= beta v (v^H A[k+1.., k..])
            for (int j = k; j < n; j++)
            {
                Complex<T> s = Complex<T>.Zero;
                for (int i = 0; i < m; i++) s += Complex<T>.Conjugate(v[i]) * a[(k + 1 + i) * n + j];
                s *= beta;
                for (int i = 0; i < m; i++) a[(k + 1 + i) * n + j] -= v[i] * s;
            }
            // right: A[.., k+1..] -= beta (A[.., k+1..] v) v^H
            for (int i = 0; i < n; i++)
            {
                Complex<T> s = Complex<T>.Zero;
                for (int j = 0; j < m; j++) s += a[i * n + k + 1 + j] * v[j];
                s *= beta;
                for (int j = 0; j < m; j++) a[i * n + k + 1 + j] -= s * Complex<T>.Conjugate(v[j]);
            }
            if (z != null)
                for (int i = 0; i < n; i++)
                {
                    Complex<T> s = Complex<T>.Zero;
                    for (int j = 0; j < m; j++) s += z[i * n + k + 1 + j] * v[j];
                    s *= beta;
                    for (int j = 0; j < m; j++) z[i * n + k + 1 + j] -= s * Complex<T>.Conjugate(v[j]);
                }
            for (int i = k + 2; i < n; i++) a[i * n + k] = Complex<T>.Zero;
        }
    }

    // ---------------------------------------------------------------- shifted QR iteration
    static bool Schur<T>(Complex<T>[] h, int n, Complex<T>[]? z, T anorm) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        int hi = n - 1, iter = 0, total = 0;
        int maxTotal = 60 * n + 120;
        while (hi >= 0)
        {
            // look for a negligible subdiagonal entry to split the problem
            int l = hi;
            while (l > 0)
            {
                T s = Complex<T>.Abs(h[(l - 1) * n + l - 1]) + Complex<T>.Abs(h[l * n + l]);
                if (s == T.Zero) s = anorm;
                if (Complex<T>.Abs(h[l * n + l - 1]) <= Eps<T>() * s) { h[l * n + l - 1] = Complex<T>.Zero; break; }
                l--;
            }
            if (l == hi) { hi--; iter = 0; continue; }          // an eigenvalue has converged
            if (++total > maxTotal) return false;
            iter++;

            Complex<T> mu;
            if (iter % 10 == 0)
            {
                // exceptional shift: breaks cycles on pathological matrices
                T ex = Complex<T>.Abs(h[hi * n + hi - 1]) + (hi > 1 ? Complex<T>.Abs(h[(hi - 1) * n + hi - 2]) : T.Zero);
                mu = h[hi * n + hi] + ex * K<T>(0.75);
            }
            else
            {
                // Wilkinson shift: the eigenvalue of the trailing 2x2 block closer to its last diagonal entry
                Complex<T> p = h[(hi - 1) * n + hi - 1], q = h[(hi - 1) * n + hi], r = h[hi * n + hi - 1], s = h[hi * n + hi];
                Complex<T> half = (p - s) / K<T>(2);
                Complex<T> disc = Complex<T>.Sqrt(half * half + q * r);
                Complex<T> mu1 = (p + s) / K<T>(2) + disc, mu2 = (p + s) / K<T>(2) - disc;
                mu = Complex<T>.Abs(mu1 - s) < Complex<T>.Abs(mu2 - s) ? mu1 : mu2;
            }

            Complex<T> x = h[l * n + l] - mu, y = h[(l + 1) * n + l];
            for (int k = l; k < hi; k++)
            {
                if (k > l) { x = h[k * n + k - 1]; y = h[(k + 1) * n + k - 1]; }
                Givens(x, y, out T c, out Complex<T> sn);

                int j0 = k > l ? k - 1 : k;
                for (int j = j0; j < n; j++)
                {
                    Complex<T> t1 = h[k * n + j], t2 = h[(k + 1) * n + j];
                    h[k * n + j] = c * t1 + sn * t2;
                    h[(k + 1) * n + j] = -Complex<T>.Conjugate(sn) * t1 + c * t2;
                }
                if (k > l) h[(k + 1) * n + k - 1] = Complex<T>.Zero;

                int iEnd = int.Min(k + 2, hi);
                for (int i = 0; i <= iEnd; i++)
                {
                    Complex<T> t1 = h[i * n + k], t2 = h[i * n + k + 1];
                    h[i * n + k] = c * t1 + Complex<T>.Conjugate(sn) * t2;
                    h[i * n + k + 1] = -sn * t1 + c * t2;
                }
                if (z != null)
                    for (int i = 0; i < n; i++)
                    {
                        Complex<T> t1 = z[i * n + k], t2 = z[i * n + k + 1];
                        z[i * n + k] = c * t1 + Complex<T>.Conjugate(sn) * t2;
                        z[i * n + k + 1] = -sn * t1 + c * t2;
                    }
            }
        }
        // below the diagonal is zero up to rounding: make it exact so T is a clean triangular matrix
        for (int i = 1; i < n; i++) for (int j = 0; j < i; j++) h[i * n + j] = Complex<T>.Zero;
        return true;
    }

    /// <summary>Complex Givens rotation G = [[c, s], [-conj(s), c]] with c real ≥ 0 and G·[x; y] = [r; 0].</summary>
    static void Givens<T>(Complex<T> x, Complex<T> y, out T c, out Complex<T> s) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        T ay = Complex<T>.Abs(y);
        if (ay == T.Zero) { c = T.One; s = Complex<T>.Zero; return; }
        T ax = Complex<T>.Abs(x);
        if (ax == T.Zero) { c = T.Zero; s = Complex<T>.Conjugate(y) / ay; return; }
        T r = T.Sqrt(ax * ax + ay * ay);
        c = ax / r;
        s = x / ax * Complex<T>.Conjugate(y) / r;
    }

    // ---------------------------------------------------------------- eigenvectors
    static Complex<T>[] Eigenvectors<T>(Complex<T>[] t, Complex<T>[] z, int n, T[] d, T anorm) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        var v = new Complex<T>[n * n];                              // row-major: column k is the k-th eigenvector
        var x = new Complex<T>[n];
        T small = T.Max(Eps<T>() * anorm, T.Epsilon);
        for (int k = n - 1; k >= 0; k--)
        {
            Array.Clear(x);
            x[k] = Complex<T>.One;
            Complex<T> lam = t[k * n + k];
            for (int j = k - 1; j >= 0; j--)
            {
                Complex<T> sum = Complex<T>.Zero;
                for (int l = j + 1; l <= k; l++) sum += t[j * n + l] * x[l];
                Complex<T> denom = t[j * n + j] - lam;
                if (Complex<T>.Abs(denom) < small) denom = small;   // repeated eigenvalue: perturb instead of dividing by zero
                x[j] = -sum / denom;
            }
            // v_k = D Z x
            T nrm = T.Zero;
            var col = new Complex<T>[n];
            for (int i = 0; i < n; i++)
            {
                Complex<T> s = Complex<T>.Zero;
                for (int j = 0; j <= k; j++) s += z[i * n + j] * x[j];
                s *= d[i];
                col[i] = s;
                nrm += s.Real * s.Real + s.Imaginary * s.Imaginary;
            }
            nrm = T.Sqrt(nrm);
            // unit norm, and the component of largest magnitude made real and positive (LAPACK's convention for complex vectors)
            int big = 0;
            for (int i = 1; i < n; i++) if (Complex<T>.Abs(col[i]) > Complex<T>.Abs(col[big])) big = i;
            Complex<T> phase = Complex<T>.Abs(col[big]) == T.Zero ? Complex<T>.One : Complex<T>.Conjugate(col[big] / Complex<T>.Abs(col[big]));
            for (int i = 0; i < n; i++) v[i * n + k] = col[i] * phase / nrm;
        }
        return v;
    }

    // ---------------------------------------------------------------- real input: exact real eigenvalues
    static void CleanReal<T>(Complex<T>[] w, Complex<T>[]? v, int n, T anorm) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        T tol = K<T>(16) * Eps<T>() * anorm;
        for (int k = 0; k < n; k++)
        {
            if (T.Abs(w[k].Imaginary) > tol) continue;
            w[k] = new Complex<T>(w[k].Real, T.Zero);
            if (v == null) continue;
            // a real eigenvalue of a real matrix has a real eigenvector (up to the phase already fixed above)
            for (int i = 0; i < n; i++) v[i * n + k] = new Complex<T>(v[i * n + k].Real, T.Zero);
            T nrm = T.Zero;
            for (int i = 0; i < n; i++) nrm += v[i * n + k].Real * v[i * n + k].Real;
            nrm = T.Sqrt(nrm);
            if (nrm > T.Zero) for (int i = 0; i < n; i++) v[i * n + k] /= nrm;
        }
    }
}

