using System.Numerics;
using MathemaSharp.Arrays;
namespace MathemaSharp.LinearAlgebra;

/// <summary>
/// Norms, the 2×2 formulas and QR least squares on <see cref="NDArray{T}"/>, generic over <c>T : IFloatingPointIeee754&lt;T&gt;</c>.
/// Products, transposes and identities are those of <c>MathemaSharp.Arrays</c>.
/// </summary>
public static class MatrixAlgebra
{
    private static T N<T>(int value) where T : IFloatingPointIeee754<T> => T.CreateChecked(value);
    private static T Epsilon<T>() where T : IFloatingPointIeee754<T> => T.BitIncrement(T.One) - T.One;
    /// <summary>L1 norm; the empty vector has norm zero.</summary>
    public static T NormL1<T>(ReadOnlySpan<T> x) where T : IFloatingPointIeee754<T>
    {
        var sum = T.Zero;
        foreach (var value in x) sum += T.Abs(value);
        return sum;
    }

    /// <summary>L2 norm with Hypot: avoids premature overflow of the squares.</summary>
    public static T NormL2<T>(ReadOnlySpan<T> x) where T : IFloatingPointIeee754<T>
    {
        var norm = T.Zero;
        foreach (var value in x) norm = T.Hypot(norm, value);
        return norm;
    }

    public static T NormInfinity<T>(ReadOnlySpan<T> x) where T : IFloatingPointIeee754<T>
    {
        var norm = T.Zero;
        foreach (var value in x) norm = T.Max(norm, T.Abs(value));
        return norm;
    }

    /// <summary>The Euclidean norm of all the elements.</summary>
    public static T FrobeniusNorm<T>(NDArray<T> a) where T : IFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(a);
        var norm = T.Zero;
        foreach (var value in a.Contiguous()) norm = T.Hypot(norm, value);
        return norm;
    }

    public static T Determinant2x2<T>(NDArray<T> a) where T : IFloatingPointIeee754<T>
    {
        Require2x2(a);
        return a[0, 0] * a[1, 1] - a[0, 1] * a[1, 0];
    }

    /// <summary>Educational 2×2 inverse. Rejects non-finite inputs and nearly singular matrices on the normalised scale.</summary>
    public static NDArray<T> Inverse2x2<T>(NDArray<T> a) where T : IFloatingPointIeee754<T>
    {
        Require2x2(a);
        var scale = T.Zero;
        foreach (var value in a.Contiguous())
        {
            if (!T.IsFinite(value)) throw new ArgumentException("Servono elementi finiti.");
            scale = T.Max(scale, T.Abs(value));
        }
        if (scale == T.Zero) throw new ArgumentException("Matrice singolare.");
        var p = a[0, 0] / scale;
        var q = a[0, 1] / scale;
        var r = a[1, 0] / scale;
        var s = a[1, 1] / scale;
        var det = p * s - q * r;
        if (T.Abs(det) <= T.CreateChecked(32) * (T.BitIncrement(T.One) - T.One))
            throw new ArgumentException("Matrice singolare o numericamente quasi singolare.");
        return NDArray<T>.Wrap([(s / det) / scale, (-q / det) / scale, (-r / det) / scale, (p / det) / scale], 2, 2);
    }

    private static void Require2x2<T>(NDArray<T> a)
    {
        ArgumentNullException.ThrowIfNull(a);
        if (a.Rank != 2 || a.Shape[0] != 2 || a.Shape[1] != 2)
            throw new ArgumentException("A 2×2 matrix is required.");
    }

    /// <summary>
    /// Least squares min‖Xβ − y‖₂ with Householder QR. It does not form XᵀX: the normal equations square the condition
    /// condizionamento, la QR no. Richiede righe ≥ colonne, dati finiti e colonne linearmente indipendenti.
    /// Normalises the system on the matrix scale; threshold min(4096 ε, √ε) and normalised reflectors.
    /// It does not estimate conditioning. Unrepresentable intermediates are reported with ArithmeticException.
    /// </summary>
    public static T[] LeastSquares<T>(NDArray<T> x, ReadOnlySpan<T> y) where T : IFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(x);
        if (x.Rank != 2) throw new ArgumentException("A matrix of regressors is required.", nameof(x));
        int m = x.Shape[0], n = x.Shape[1];
        if (y.Length != m) throw new ArgumentException("Lunghezze diverse.");
        if (m < n) throw new ArgumentException("Servono almeno tante osservazioni quanti regressori.");
        var a = x.ToArray();   // row-major, m × n
        var b = y.ToArray();
        var diagonal = new T[n];
        var scale = T.Zero;
        foreach (var v in a)
        {
            if (!T.IsFinite(v)) throw new ArgumentException("Regressori finiti richiesti.", nameof(x));
            scale = T.Max(scale, T.Abs(v));
        }
        foreach (var v in y)
            if (!T.IsFinite(v)) throw new ArgumentException("Termine noto finito richiesto.", nameof(y));
        if (n == 0) return [];
        if (scale == T.Zero) throw new ArgumentException("Regressori linearmente dipendenti.", nameof(x));
        for (var i = 0; i < m; i++)
        {
            b[i] /= scale;
            if (!T.IsFinite(b[i])) throw new ArithmeticException("Normalised system not representable.");
            for (var j = 0; j < n; j++) a[i*n+j] /= scale;
        }
        var epsilon = Epsilon<T>();
        var threshold = T.Min(N<T>(4096) * epsilon, T.Sqrt(epsilon));
        var two = N<T>(2);

        for (var k = 0; k < n; k++)
        {
            var norm = T.Zero;
            for (var i = k; i < m; i++) norm = T.Hypot(norm, a[i*n+k]);
            if (!T.IsFinite(norm)) throw new ArithmeticException("QR norm not representable.");
            if (norm <= threshold) throw new ArgumentException("Regressori linearmente dipendenti.");
            // Reflector first scaled by norm, then made unit: avoids squares of large values.
            var sign = a[k*n+k] > T.Zero ? T.One : -T.One;
            var alpha = -sign * norm;
            for (var i = k; i < m; i++) a[i*n+k] /= norm;
            a[k*n+k] += sign;
            var vNorm = T.Zero;
            for (var i = k; i < m; i++) vNorm = T.Hypot(vNorm, a[i*n+k]);
            for (var i = k; i < m; i++) a[i*n+k] /= vNorm;
            // H = I − 2vvᵀ/‖v‖² applicata alle colonne successive e al termine noto.
            for (var j = k + 1; j < n; j++)
            {
                var s = T.Zero;
                for (var i = k; i < m; i++) s += a[i*n+k] * a[i*n+j];
                var f = two * s;
                if (!T.IsFinite(f)) throw new ArithmeticException("QR projection not representable.");
                for (var i = k; i < m; i++) a[i*n+j] -= f * a[i*n+k];
            }
            var sb = T.Zero;
            for (var i = k; i < m; i++) sb += a[i*n+k] * b[i];
            var fb = two * sb;
            if (!T.IsFinite(fb)) throw new ArithmeticException("Projection of the right-hand side not representable.");
            for (var i = k; i < m; i++) b[i] -= fb * a[i*n+k];
            diagonal[k] = alpha;
        }

        var beta = new T[n];
        for (var k = n - 1; k >= 0; k--)
        {
            var s = b[k];
            for (var j = k + 1; j < n; j++) s -= a[k*n+j] * beta[j];
            beta[k] = s / diagonal[k];
            if (!T.IsFinite(beta[k])) throw new ArithmeticException("Solution not representable.");
        }
        return beta;
    }
}
