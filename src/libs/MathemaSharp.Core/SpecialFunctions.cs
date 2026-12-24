// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Globalization;
using System.Numerics;

namespace MathemaSharp.Core;

/// <summary>
/// The error function, the gamma function, the Bessel function of the first kind and the accurate small-argument exponential and logarithm, generic over the IEEE formats (<c>float</c>, <c>double</c>, <c>Decimal32/64/128</c>).
/// The algorithms are the ones libm-class implementations use, so in <c>double</c> the results agree with C99 <c>erf</c>, <c>erfc</c>,
/// <c>tgamma</c> and <c>lgamma</c> (CPython's <c>math</c> module) to a few units in the last place.
/// </summary>
/// <remarks>
/// <see cref="Erf{T}"/> and <see cref="Erfc{T}"/> need nothing but <c>exp</c>: a positive power series where it is stable, a continued fraction in the tail.
/// <see cref="Gamma{T}"/> and <see cref="LogAbsGamma{T}"/> use a rational Lanczos sum (g = 6.0246800407767296) whose coefficients are read in the format of the call
/// from decimal strings; they reach into the range of <c>float</c> (about 1e10 in the coefficients), so <c>Half</c> is not supported for them.
/// The accuracy is that of binary64 even in the wider decimal formats: the algorithm is not a 34-digit one.
/// </remarks>
public static class SpecialFunctions
{
    private static class Lanczos<T> where T : IFloatingPointIeee754<T>
    {
        public static readonly T G = P("6.024680040776729583740234375");
        public static readonly T GMinusHalf = P("5.524680040776729583740234375");
        public static readonly T[] Num =
        {
            P("23531376880.410759688572007674451636754734846804940"), P("42919803642.649098768957899047001988850926355848959"),
            P("35711959237.355668049440185451547166705960488635843"), P("17921034426.037209699919755754458931112671403265390"),
            P("6039542586.3520280050642916443072979210699388420708"), P("1439720407.3117216736632230727949123939715485786772"),
            P("248874557.86205415651146038641322942321632125127801"), P("31426415.585400194380614231628318205362874684987640"),
            P("2876370.6289353724412254090516208496135991145378768"), P("186056.26539522349504029498971604569928220784236328"),
            P("8071.6720023658162106380029022722506138218516325024"), P("210.82427775157934587250973392071336271166969580291"),
            P("2.5066282746310002701649081771338373386264310793408"),
        };
        public static readonly T[] Den =
        {
            T.Zero, P("39916800"), P("120543840"), P("150917976"), P("105258076"), P("45995730"), P("13339535"),
            P("2637558"), P("357423"), P("32670"), P("1925"), P("66"), T.One,
        };
        private static T P(string s) => T.Parse(s, CultureInfo.InvariantCulture);
    }

    private const int MaxIterations = 2000;

    private static T Ulp<T>() where T : IFloatingPointIeee754<T> => T.BitIncrement(T.One) - T.One;
    private static T Two<T>() where T : IFloatingPointIeee754<T> => T.One + T.One;
    private static T Half<T>() where T : IFloatingPointIeee754<T> => T.One / Two<T>();

    /// <summary>e^x − 1, accurate for small |x| (Kahan's formula, a few ulp). The BCL's <c>double.ExpM1</c> and <c>GenericMath.ExpM1</c> are <c>Exp(x) − 1</c> on this runtime:
    /// <c>ExpM1(1e-20)</c> is 0 and <c>ExpM1(1e-10)</c> is wrong from the eighth digit. ExpM1(±0) = ±0, ExpM1(−∞) = −1, ExpM1(+∞) = +∞, an overflow gives +∞, NaN gives NaN.</summary>
    public static T ExpM1<T>(T x) where T : IFloatingPointIeee754<T>
    {
        var u = T.Exp(x);
        if (u == T.One) return x;
        if (T.IsInfinity(u) || T.IsNaN(u)) return u;
        var um1 = u - T.One;
        if (um1 == -T.One) return um1;
        return um1 * x / T.Log(u);
    }

    /// <summary>ln(1 + x), accurate for small |x| (Goldberg's formula, a few ulp). The BCL's <c>double.LogP1</c> and <c>GenericMath.LogP1</c> are <c>Log(1 + x)</c> on this runtime.
    /// LogP1(±0) = ±0, LogP1(−1) = −∞, x &lt; −1 gives NaN, LogP1(+∞) = +∞, NaN gives NaN.</summary>
    public static T LogP1<T>(T x) where T : IFloatingPointIeee754<T>
    {
        var u = T.One + x;
        if (u == T.One) return x;
        if (T.IsInfinity(u) || T.IsNaN(u)) return T.Log(u);
        return T.Log(u) * x / (u - T.One);
    }

    /// <summary>The error function erf(x) = 2/√π ∫₀ˣ e^(−t²) dt. Odd, erf(±∞) = ±1, NaN gives NaN, erf(−0) = −0.</summary>
    public static T Erf<T>(T x) where T : IFloatingPointIeee754<T>
    {
        if (T.IsNaN(x)) return x;
        if (T.IsInfinity(x)) return T.CopySign(T.One, x);
        var a = T.Abs(x);
        return T.CopySign(a < Two<T>() ? ErfSeries(a) : T.One - ErfcFraction(a), x);
    }

    /// <summary>The complementary error function erfc(x) = 1 − erf(x), accurate in the tail (erfc(26) = 5.6e-296 in double). erfc(+∞) = 0, erfc(−∞) = 2, NaN gives NaN.</summary>
    public static T Erfc<T>(T x) where T : IFloatingPointIeee754<T>
    {
        if (T.IsNaN(x)) return x;
        if (T.IsPositiveInfinity(x)) return T.Zero;
        if (T.IsNegativeInfinity(x)) return Two<T>();
        var a = T.Abs(x);
        var positive = a < T.One ? T.One - ErfSeries(a) : ErfcFraction(a);
        return T.IsNegative(x) ? Two<T>() - positive : positive;
    }

    // erf(a) = 2/√π · e^(−a²) · Σ 2ⁿ a^(2n+1) / (2n+1)!!   — every term is positive, so there is no cancellation.
    private static T ErfSeries<T>(T a) where T : IFloatingPointIeee754<T>
    {
        var term = a;
        var sum = a;
        var a2 = a * a;
        var ulp = Ulp<T>() / (Two<T>() * Two<T>());
        for (var n = 0; n < MaxIterations; n++)
        {
            term *= Two<T>() * a2 / T.CreateChecked(2 * n + 3);
            sum += term;
            if (term <= ulp * sum) break;
        }
        return Two<T>() / T.Sqrt(T.Pi) * T.Exp(-a2) * sum;
    }

    // erfc(a) = e^(−a²)/√π / (a + (1/2)/(a + 1/(a + (3/2)/(a + 2/(a + …)))))  for a ≥ 1, by the modified Lentz method.
    private static T ErfcFraction<T>(T a) where T : IFloatingPointIeee754<T>
    {
        var tiny = T.Epsilon;
        var f = a;
        var c = a;
        var d = T.Zero;
        var ulp = Ulp<T>();
        for (var k = 1; k < MaxIterations; k++)
        {
            var an = T.CreateChecked(k) / Two<T>();
            d = a + an * d;
            d = d == T.Zero ? T.One / tiny : T.One / d;
            c = a + an / c;
            var delta = c * d;
            f *= delta;
            if (T.Abs(delta - T.One) <= ulp) break;
        }
        return T.Exp(-(a * a)) / T.Sqrt(T.Pi) / f;
    }

    private static T LanczosSum<T>(T x) where T : IFloatingPointIeee754<T>
    {
        var num = T.Zero;
        var den = T.Zero;
        var coefficients = Lanczos<T>.Num;
        var denominators = Lanczos<T>.Den;
        if (x < T.CreateChecked(5))
            for (var i = coefficients.Length; --i >= 0;) { num = num * x + coefficients[i]; den = den * x + denominators[i]; }
        else
            for (var i = 0; i < coefficients.Length; i++) { num = num / x + coefficients[i]; den = den / x + denominators[i]; }
        return num / den;
    }

    /// <summary>The gamma function Γ(x), for positive and negative arguments. The poles (zero and the negative integers) and −∞ give NaN, +∞ gives +∞,
    /// an argument whose result is out of range gives +∞ (for x &gt; 171.62 in double). Positive integers up to 23 return the exact factorial.</summary>
    public static T Gamma<T>(T x) where T : IFloatingPointIeee754<T>
    {
        if (T.IsNaN(x)) return x;
        if (T.IsPositiveInfinity(x)) return x;
        if (T.IsNegativeInfinity(x)) return T.NaN;
        if (x == T.Zero) return T.NaN;
        if (x < T.Zero && T.Floor(x) == x) return T.NaN;
        if (x > T.Zero && T.Floor(x) == x && x <= T.CreateChecked(23))
        {
            var factorial = T.One;
            for (var k = 2; T.CreateChecked(k) < x; k++) factorial *= T.CreateChecked(k);
            return factorial;
        }
        var ax = T.Abs(x);
        if (ax < T.CreateChecked(1e-20)) return T.One / x;
        if (ax > T.CreateChecked(200)) return x > T.Zero ? T.PositiveInfinity : T.Zero / -T.SinPi(x);

        var half = Half<T>();
        var y = ax + Lanczos<T>.GMinusHalf;
        T q, z;
        if (ax > Lanczos<T>.GMinusHalf) { q = y - ax; z = q - Lanczos<T>.GMinusHalf; }
        else { q = y - Lanczos<T>.GMinusHalf; z = q - ax; }
        z = z * Lanczos<T>.G / y;

        T r;
        // As libm does, the power y^(x-1/2) is split into two square-root factors where it would leave the range of the format (x >= 140 in double, about 26 in float).
        var split = ax >= T.CreateChecked(140);
        if (x < T.Zero)
        {
            r = -T.Pi / T.SinPi(ax) / ax * T.Exp(y) / LanczosSum(ax);
            r -= z * r;
            var power = split ? T.PositiveInfinity : T.Pow(y, ax - half);
            if (!T.IsInfinity(power)) r /= power;
            else { var root = T.Pow(y, ax / Two<T>() - half / Two<T>()); r /= root; r /= root; }
        }
        else
        {
            r = LanczosSum(ax) / T.Exp(y);
            r -= z * r;
            var power = split ? T.PositiveInfinity : T.Pow(y, ax - half);
            if (!T.IsInfinity(power)) r *= power;
            else { var root = T.Pow(y, ax / Two<T>() - half / Two<T>()); r *= root; r *= root; }
        }
        return r;
    }

    /// <summary>ln |Γ(x)|, for every real x. The poles (zero and the negative integers) and ±∞ give +∞, NaN gives NaN; Γ(1) and Γ(2) give exactly 0.</summary>
    public static T LogAbsGamma<T>(T x) where T : IFloatingPointIeee754<T>
    {
        if (T.IsNaN(x)) return x;
        if (T.IsInfinity(x)) return T.PositiveInfinity;
        if (x == T.One || x == Two<T>()) return T.Zero;
        var ax = T.Abs(x);
        if (ax < T.CreateChecked(1e-20)) return -T.Log(ax);
        var half = Half<T>();
        var r = T.Log(LanczosSum(ax)) - Lanczos<T>.G;
        r += (ax - half) * (T.Log(ax + Lanczos<T>.G - half) - T.One);
        if (x < T.Zero) r = T.Log(T.Pi) - T.Log(T.Abs(T.SinPi(ax))) - T.Log(ax) - r;
        return r;
    }

    /// <summary>
    /// The Bessel function of the first kind J<sub>ν</sub>(x), for a real order ν and a real argument x.
    /// </summary>
    /// <remarks>
    /// <para>Where the power series Σ (−1)<sup>k</sup> (x/2)<sup>2k+ν</sup> / (k! Γ(k+ν+1)) has no term larger than one (or than its first term) it is summed
    /// directly: small x, or an order larger than the argument. Elsewhere Bessel's integral (1/π)∫<sub>0</sub><sup>π</sup> cos(ντ − x sin τ) dτ is used:
    /// for an integer order by the trapezoidal rule, which is exact up to rounding for this periodic integrand once the step is fine enough,
    /// and for any other order with Schläfli's correction −(sin νπ/π)∫<sub>0</sub><sup>∞</sup> e<sup>−x sinh t − νt</sup> dt, both by composite
    /// 16-point Gauss-Legendre quadrature.</para>
    /// <para>In <c>double</c> the error is a few units of 1e-15 in absolute terms (against GNU Octave's <c>besselj</c>, see the tests); values much
    /// smaller than one (an order well above the argument, near a zero) are accurate in relative terms only on the series side. The wider decimal
    /// formats get the same algorithm, not more digits; <c>Half</c> is not supported (Γ). A negative argument is allowed for an integer order,
    /// J<sub>n</sub>(−x) = (−1)<sup>n</sup> J<sub>n</sub>(x); for any other order the result is complex and this real function returns NaN.
    /// J<sub>ν</sub>(0) is 1 for ν = 0, 0 for ν &gt; 0 or a negative integer, and infinite for a negative non-integer ν.</para>
    /// </remarks>
    public static T BesselJ<T>(T nu, T x) where T : IFloatingPointIeee754<T>
    {
        if (T.IsNaN(nu) || T.IsNaN(x) || T.IsInfinity(nu)) return T.NaN;
        bool integer = T.IsInteger(nu);
        if (integer && nu < T.Zero)
        {
            var r = BesselJ(-nu, x);                       // J_{-n} = (-1)^n J_n
            return T.IsOddInteger(nu) ? -r : r;
        }
        if (x < T.Zero)
        {
            if (!integer) return T.NaN;
            var r = BesselJ(nu, -x);
            return T.IsOddInteger(nu) ? -r : r;
        }
        if (T.IsPositiveInfinity(x)) return T.Zero;
        if (T.IsZero(x))
        {
            if (T.IsZero(nu)) return T.One;
            if (nu > T.Zero) return T.Zero;
            // a negative non-integer order: (x/2)^nu / Gamma(nu+1) diverges with the sign of Gamma(nu+1)
            return Gamma(nu + T.One) > T.Zero ? T.PositiveInfinity : T.NegativeInfinity;
        }
        if (BesselSeries(nu, x, out T series)) return series;
        return integer ? BesselIntegerIntegral(nu, x) : BesselSchlafli(nu, x);
    }

    // The ascending series. Returns false (and leaves the choice to the integral) when a term grows past one and past
    // the first term, because then the cancellation costs more than the integral's absolute error.
    private static bool BesselSeries<T>(T nu, T x, out T sum) where T : IFloatingPointIeee754<T>
    {
        sum = T.Zero;
        var half = x / Two<T>();
        var nu1 = nu + T.One;
        var logFirst = nu * T.Log(half) - LogAbsGamma(nu1);
        var term = T.Exp(logFirst);
        if (T.IsInfinity(term)) return false;
        if (nu1 < T.Zero && Gamma(nu1) < T.Zero) term = -term;
        var q = -half * half;
        var first = T.Abs(term);
        var maxTerm = first;
        var four = Two<T>() + Two<T>();
        var tiny = Ulp<T>() / (four + four);
        sum = term;
        var k = T.Zero;
        for (int i = 1; i < MaxIterations; i++)
        {
            k += T.One;
            term *= q / (k * (k + nu));
            sum += term;
            var a = T.Abs(term);
            if (a > maxTerm) { maxTerm = a; if (maxTerm > T.One && maxTerm > four * first) return false; }
            if (T.IsZero(a) || (a <= tiny * T.Abs(sum) && k > -nu)) return true;
        }
        return false;
    }

    // (1/pi) * integral_0^pi cos(n tau - x sin tau) dtau. The integrand is even and 2pi-periodic, so the trapezoidal rule
    // on [0, pi] aliases only Fourier modes beyond 2N - n, which carry J_{2N-n}(x): negligible once 2N exceeds n + x by a margin.
    private static T BesselIntegerIntegral<T>(T n, T x) where T : IFloatingPointIeee754<T>
    {
        var estimate = n + x + T.CreateChecked(10) * T.Cbrt(x) + T.CreateChecked(64);
        int panels = int.CreateSaturating(T.Min(estimate, T.CreateChecked(1 << 20)));
        var h = T.Pi / T.CreateChecked(panels);
        var s = T.Zero;
        for (int i = 0; i <= panels; i++)
        {
            var t = T.CreateChecked(i) * h;
            var f = T.Cos(n * t - x * T.Sin(t));
            s += i == 0 || i == panels ? f / Two<T>() : f;
        }
        return s * h / T.Pi;
    }

    // Schlafli's integral, valid for x > 0 and every real order.
    private static T BesselSchlafli<T>(T nu, T x) where T : IFloatingPointIeee754<T>
    {
        // cos(nu t - x sin t) turns about (|nu| + x) / pi times over [0, pi]: a few 16-point panels per turn reach rounding level
        var turns = T.Ceiling((T.Abs(nu) + x) / Two<T>()) + T.CreateChecked(4);
        int panels = int.CreateSaturating(T.Min(turns, T.CreateChecked(1 << 16)));
        var first = GaussLegendre(t => T.Cos(nu * t - x * T.Sin(t)), T.Zero, T.Pi, panels) / T.Pi;
        var s = T.SinPi(nu);
        if (T.IsZero(s)) return first;
        // e^{-x sinh t - nu t} is below 1e-20 of its peak once x sinh t + nu t exceeds the peak's exponent by 46
        var step = T.CreateChecked(0.0625);
        var limit = T.CreateChecked(1000);
        var drop = T.CreateChecked(46);
        T peak = T.Zero, upper = limit;
        for (var t = T.Zero; t < limit; t += step)
        {
            var e = -(x * T.Sinh(t) + nu * t);
            if (e > peak) peak = e;
            if (e < peak - drop) { upper = t; break; }
        }
        int tailPanels = int.CreateSaturating(T.Ceiling(upper * Two<T>() * Two<T>())) + 8;
        var second = GaussLegendre(t => T.Exp(-(x * T.Sinh(t) + nu * t)), T.Zero, upper, tailPanels);
        return first - s / T.Pi * second;
    }

    private static class Legendre16<T> where T : IFloatingPointIeee754<T>
    {
        public static readonly (T[] Nodes, T[] Weights) Rule = LegendreRule<T>(16);
    }

    // Composite Gauss-Legendre rule with 16 points per panel.
    private static T GaussLegendre<T>(Func<T, T> f, T a, T b, int panels) where T : IFloatingPointIeee754<T>
    {
        var (nodes, weights) = Legendre16<T>.Rule;
        var h = (b - a) / T.CreateChecked(panels);
        var halfH = h / Two<T>();
        var sum = T.Zero;
        for (int p = 0; p < panels; p++)
        {
            var mid = a + (T.CreateChecked(p) + Half<T>()) * h;
            var part = T.Zero;
            for (int i = 0; i < nodes.Length; i++) part += weights[i] * f(mid + halfH * nodes[i]);
            sum += part * halfH;
        }
        return sum;
    }

    // Nodes and weights of the n-point Gauss-Legendre rule on [-1, 1], by Newton's method on P_n.
    private static (T[] Nodes, T[] Weights) LegendreRule<T>(int n) where T : IFloatingPointIeee754<T>
    {
        var x = new T[n];
        var w = new T[n];
        var tn = T.CreateChecked(n);
        for (int i = 0; i < (n + 1) / 2; i++)
        {
            var z = T.Cos(T.Pi * (T.CreateChecked(i) + T.CreateChecked(0.75)) / (tn + Half<T>()));
            T dp = T.Zero;
            for (int it = 0; it < 100; it++)
            {
                (var p1, dp) = Legendre(n, z);
                var dz = p1 / dp;
                z -= dz;
                if (T.Abs(dz) <= Ulp<T>()) break;
            }
            (_, dp) = Legendre(n, z);
            x[i] = -z;
            x[n - 1 - i] = z;
            w[i] = w[n - 1 - i] = Two<T>() / ((T.One - z * z) * dp * dp);
        }
        return (x, w);
    }

    // P_n(z) and its derivative, by the three-term recurrence.
    private static (T P, T Derivative) Legendre<T>(int n, T z) where T : IFloatingPointIeee754<T>
    {
        T p0 = T.One, p1 = z;
        for (int k = 2; k <= n; k++)
        {
            var tk = T.CreateChecked(k);
            var p2 = ((tk + tk - T.One) * z * p1 - (tk - T.One) * p0) / tk;
            p0 = p1;
            p1 = p2;
        }
        return (p1, T.CreateChecked(n) * (z * p1 - p0) / (z * z - T.One));
    }
}
