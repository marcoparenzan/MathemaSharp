// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;

namespace MathemaSharp.Kernels;

/// <summary>How a quantile is read from the sorted values. The continuous methods follow Hyndman and Fan (1996), numbered as there; the
/// others are the names of <c>numpy.quantile</c>'s <c>method</c> argument. MATLAB's <c>quantile</c> and Octave's default (method 5) are
/// <see cref="Hazen"/>; NumPy's default is <see cref="Linear"/>. There is no default here. Not verified: that every method matches the other
/// language on a numerical corpus (the kernel tests check values worked out by hand from the definitions).</summary>
public enum QuantileMethod
{
    /// <summary>Hyndman-Fan 1: the smallest value whose empirical CDF is at least q (<c>inverted_cdf</c>).</summary>
    InvertedCdf,
    /// <summary>Hyndman-Fan 2: as <see cref="InvertedCdf"/>, but the mean of two neighbours where the CDF equals q exactly (<c>averaged_inverted_cdf</c>).</summary>
    AveragedInvertedCdf,
    /// <summary>Hyndman-Fan 3: the nearest order statistic, ties to the even one: the value at position max(round-half-even(n·q), 1) (<c>closest_observation</c>; SAS, Octave method 3).</summary>
    ClosestObservation,
    /// <summary>Hyndman-Fan 4: linear interpolation of the empirical CDF, position n·q (<c>interpolated_inverted_cdf</c>).</summary>
    InterpolatedInvertedCdf,
    /// <summary>Hyndman-Fan 5: position n·q + 1/2 (<c>hazen</c>). MATLAB and Octave default.</summary>
    Hazen,
    /// <summary>Hyndman-Fan 6: position (n + 1)·q (<c>weibull</c>).</summary>
    Weibull,
    /// <summary>Hyndman-Fan 7: position (n − 1)·q + 1 (<c>linear</c>). NumPy default.</summary>
    Linear,
    /// <summary>Hyndman-Fan 8: position (n + 1/3)·q + 1/3 (<c>median_unbiased</c>).</summary>
    MedianUnbiased,
    /// <summary>Hyndman-Fan 9: position (n + 1/4)·q + 3/8 (<c>normal_unbiased</c>).</summary>
    NormalUnbiased,
    /// <summary>The value at position ⌊(n − 1)·q⌋ (<c>lower</c>).</summary>
    Lower,
    /// <summary>The value at position ⌈(n − 1)·q⌉ (<c>higher</c>).</summary>
    Higher,
    /// <summary>The value at position (n − 1)·q rounded to the nearest integer, halves to even (<c>nearest</c>).</summary>
    Nearest,
    /// <summary>The mean of the values at ⌊(n − 1)·q⌋ and ⌈(n − 1)·q⌉ (<c>midpoint</c>).</summary>
    Midpoint,
}

/// <summary>Which values the last histogram bin takes.</summary>
public enum HistogramLastBin
{
    /// <summary>The last bin is closed: <c>edge[n−1] ≤ x ≤ edge[n]</c>; there are <c>edges − 1</c> bins (<c>numpy.histogram</c>).</summary>
    ClosedInterval,
    /// <summary>An extra last bin counts only the values equal to the last edge; there are as many bins as edges (MATLAB and Octave <c>histc</c>).</summary>
    ExactLastEdge,
}

/// <summary>How <see cref="Statistics.Gradient{T}(ReadOnlySpan{T}, Lane, ReadOnlySpan{T}, Span{T}, GradientScheme)"/> differentiates over non-uniform sample positions.</summary>
public enum GradientScheme
{
    /// <summary>NumPy's second-order formula over the two neighbouring intervals (exact for a quadratic).</summary>
    SecondOrder,
    /// <summary>The plain central difference <c>(y[k+1] − y[k−1])/(x[k+1] − x[k−1])</c> (MATLAB and Octave).</summary>
    Central,
}

/// <summary>The result of <see cref="Statistics.Comoments{T}"/>.</summary>
public readonly record struct Comoments<T>(long Count, T MeanX, T MeanY, T SumSquaresX, T SumSquaresY, T SumProducts) where T : IFloatingPointIeee754<T>
{
    /// <summary>Pearson's correlation, kept in [-1, 1]; NaN when a series is constant.</summary>
    public T Correlation
    {
        get
        {
            T divisor = T.Sqrt(SumSquaresX * SumSquaresY);
            return divisor == T.Zero ? T.NaN : T.Clamp(SumProducts / divisor, -T.One, T.One);
        }
    }

    public T Covariance(int ddof = 1) => Count > ddof ? SumProducts / T.CreateChecked(Count - ddof) : T.NaN;
}

/// <summary>The rank given to tied elements: their mean position, the first, the last, their order of appearance, or the number of
/// their group.</summary>
public enum RankMethod { Average, Min, Max, First, Dense }

/// <summary>Order statistics, counting and numerical integration or differentiation along a lane. Same conventions as <see cref="Reductions"/>:
/// semantic choices are parameters, results are written lane by lane, destinations must not overlap sources.</summary>
public static class Statistics
{
    /// <summary>Ranks, from 1, the elements listed in <paramref name="order"/>, which is already in rank order:
    /// <paramref name="startsGroup"/> is true where an element is not tied with the one before it. Each rank is written at the
    /// element's own position in <paramref name="ranks"/>; the other positions are left alone. Returns the number of groups of ties.</summary>
    public static int Rank<T>(ReadOnlySpan<int> order, ReadOnlySpan<bool> startsGroup, Span<T> ranks, RankMethod method)
        where T : IFloatingPointIeee754<T>
    {
        if (startsGroup.Length != order.Length) throw new ArgumentException("One flag for each element of the order.", nameof(startsGroup));
        int groups = 0;
        for (int first = 0, end; first < order.Length; first = end)
        {
            for (end = first + 1; end < order.Length && !startsGroup[end]; end++) { }
            groups++;
            for (int k = first; k < end; k++)
                ranks[order[k]] = method switch
                {
                    RankMethod.Average => T.CreateChecked(first + 1 + end) / T.CreateChecked(2),
                    RankMethod.Min => T.CreateChecked(first + 1),
                    RankMethod.Max => T.CreateChecked(end),
                    RankMethod.First => T.CreateChecked(k + 1),
                    RankMethod.Dense => T.CreateChecked(groups),
                    _ => throw new ArgumentOutOfRangeException(nameof(method)),
                };
        }
        return groups;
    }

    // ------------------------------------------------------------------ quantile

    /// <summary>Quantiles with the probabilities in <c>double</c>, the positions NumPy and MATLAB use for data of any type.</summary>
    public static void Quantile<T>(ReadOnlySpan<T> src, Lane lane, ReadOnlySpan<double> q, Span<T> dst, QuantileMethod method, NanPolicy nan = NanPolicy.Propagate)
        where T : IFloatingPointIeee754<T>
        => Quantile<T, double>(src, lane, q, dst, method, nan);

    /// <summary>Quantiles of each lane. <paramref name="q"/> holds probabilities in [0, 1]; the positions in the sorted lane are computed in their type
    /// <typeparamref name="TPosition"/> and only the interpolation weight is converted to <typeparamref name="T"/>. NumPy and MATLAB compute positions in
    /// double whatever the data are, which is what the overload without <c>TPosition</c> does. The result for lane <c>l</c> and probability <c>j</c> is
    /// written at <c>dst[j * lane.Count + l]</c> (probability-major, as NumPy puts the probability axis first); the adapter moves the axis where its
    /// language wants it. Each lane is copied and sorted (O(n log n)). With <see cref="NanPolicy.Propagate"/> a lane containing NaN gives NaN;
    /// with Omit NaNs are dropped first; a lane with no value left gives NaN. Throws for a probability outside [0, 1] or NaN.</summary>
    public static void Quantile<T, TPosition>(ReadOnlySpan<T> src, Lane lane, ReadOnlySpan<TPosition> q, Span<T> dst, QuantileMethod method, NanPolicy nan = NanPolicy.Propagate)
        where T : IFloatingPointIeee754<T> where TPosition : IFloatingPointIeee754<TPosition>
    {
        lane.CheckSource(src.Length, nameof(src));
        for (int j = 0; j < q.Length; j++)
            if (!(q[j] >= TPosition.Zero && q[j] <= TPosition.One)) throw new ArgumentOutOfRangeException(nameof(q), "Probabilities must lie in [0, 1].");
        if (dst.Length < checked(lane.Count * q.Length)) throw new ArgumentException("Destination is shorter than lanes × probabilities.", nameof(dst));
        if (lane.Count > 0 && q.Length > 0 && src.Overlaps(dst)) throw new ArgumentException("Destination must not overlap the source.", nameof(dst));
        var buf = new T[lane.Length];
        for (int l = 0; l < lane.Count; l++)
        {
            int p = lane.Start(l), n = 0;
            bool hasNan = false;
            for (int k = 0; k < lane.Length; k++, p += lane.Inner)
            {
                T x = src[p];
                if (T.IsNaN(x)) { hasNan = true; continue; }
                buf[n++] = x;
            }
            if (n == 0 || (hasNan && nan == NanPolicy.Propagate))
            {
                for (int j = 0; j < q.Length; j++) dst[j * lane.Count + l] = T.NaN;
                continue;
            }
            var sorted = buf.AsSpan(0, n);
            sorted.Sort();
            for (int j = 0; j < q.Length; j++) dst[j * lane.Count + l] = QuantileOfSorted<T, TPosition>(sorted, q[j], method);
        }
    }

    static T QuantileOfSorted<T, TPosition>(ReadOnlySpan<T> x, TPosition q, QuantileMethod method)
        where T : IFloatingPointIeee754<T> where TPosition : IFloatingPointIeee754<TPosition>
    {
        int n = x.Length;
        TPosition one = TPosition.One, half = TPosition.CreateChecked(0.5), three = TPosition.CreateChecked(3), four = TPosition.CreateChecked(4);
        TPosition nn = TPosition.CreateChecked(n);
        switch (method)
        {
            case QuantileMethod.InvertedCdf:
                return x[Index(TPosition.Ceiling(nn * q) - one, n)];
            case QuantileMethod.AveragedInvertedCdf:
            {
                TPosition nq = nn * q, c = TPosition.Ceiling(nq);
                if (nq == c && nq >= one && nq < nn) return Lerp(x[Index(c - one, n)], x[Index(c, n)], half);
                return x[Index(c - one, n)];
            }
            case QuantileMethod.ClosestObservation:
                return x[Index(TPosition.Max(TPosition.Round(nn * q, MidpointRounding.ToEven), one) - one, n)];
            case QuantileMethod.Lower: return x[Index(TPosition.Floor((nn - one) * q), n)];
            case QuantileMethod.Higher: return x[Index(TPosition.Ceiling((nn - one) * q), n)];
            case QuantileMethod.Nearest: return x[Index(TPosition.Round((nn - one) * q, MidpointRounding.ToEven), n)];
            case QuantileMethod.Midpoint:
            {
                TPosition v = (nn - one) * q;
                return Lerp(x[Index(TPosition.Floor(v), n)], x[Index(TPosition.Ceiling(v), n)], half);
            }
        }
        // continuous methods: virtual 0-based index, clipped to [0, n-1], then linear interpolation between neighbours
        TPosition virt = method switch
        {
            QuantileMethod.InterpolatedInvertedCdf => nn * q - one,
            QuantileMethod.Hazen => nn * q + half - one,
            QuantileMethod.Weibull => nn * q + q - one,
            QuantileMethod.Linear => (nn - one) * q,
            QuantileMethod.MedianUnbiased => nn * q + (one / three) + q / three - one,
            QuantileMethod.NormalUnbiased => nn * q + TPosition.CreateChecked(0.375) + q / four - one,
            _ => throw new ArgumentOutOfRangeException(nameof(method)),
        };
        if (virt < TPosition.Zero) virt = TPosition.Zero;
        if (virt > nn - one) virt = nn - one;
        int prev = int.CreateChecked(TPosition.Floor(virt)), next = Math.Min(prev + 1, n - 1);
        // Like NumPy, also at the last element, where its weight is n rather than 0: with infinities inf - inf gives NaN, and a
        // zero keeps or loses its sign as there.
        TPosition gamma = virt >= nn - one ? nn : virt - TPosition.CreateChecked(prev);
        return Lerp(x[prev], x[next], gamma);
    }

    static int Index<TPosition>(TPosition index0, int n) where TPosition : IFloatingPointIeee754<TPosition>
        => index0 <= TPosition.Zero ? 0 : index0 >= TPosition.CreateChecked(n - 1) ? n - 1 : int.CreateTruncating(index0);

    static T Step<T>(bool uniform, T h, ReadOnlySpan<T> x, int k) where T : IFloatingPointIeee754<T> => uniform ? h : x[k + 1] - x[k];

    /// <summary>NumPy's interpolation with the weight <paramref name="gamma"/> in [0, 1] kept in the type of the positions: <c>a + (b − a)·γ</c>, or <c>b − (b − a)·(1 − γ)</c> when γ ≥ 1/2, so that
    /// the result is monotone in γ and exact at both ends. Both weights are computed in that type and then converted to <typeparamref name="T"/>.</summary>
    static T Lerp<T, TPosition>(T a, T b, TPosition gamma) where T : IFloatingPointIeee754<T> where TPosition : IFloatingPointIeee754<TPosition>
    {
        T d = b - a;
        return gamma >= TPosition.CreateChecked(0.5) ? b - d * T.CreateChecked(TPosition.One - gamma) : a + d * T.CreateChecked(gamma);
    }

    // ------------------------------------------------------------------ weighted variance

    /// <summary>Variance of each lane about its weighted mean, divided by the sum of the weights (MATLAB and Octave <c>var(x, w)</c>).
    /// <paramref name="weights"/> holds non-negative weights: one per position of a lane, shared by all the lanes, or one per element of the
    /// source, in its layout. With <see cref="NanPolicy.Omit"/> a NaN leaves out its value and its weight.</summary>
    public static void WeightedVariance<T>(ReadOnlySpan<T> src, Lane lane, ReadOnlySpan<T> weights, Span<T> dst, NanPolicy nan = NanPolicy.Propagate)
        where T : IFloatingPointIeee754<T>
    {
        lane.CheckSource(src.Length, nameof(src));
        bool perElement = weights.Length == lane.Total;
        if (!perElement && weights.Length != lane.Length) throw new ArgumentException("There must be one weight for each position of a lane, or for each element.", nameof(weights));
        if (dst.Length < lane.Count) throw new ArgumentException("Destination is shorter than the number of lanes.", nameof(dst));
        foreach (var w in weights)
            if (!(w >= T.Zero)) throw new ArgumentException("Weights must not be negative or NaN.", nameof(weights));
        for (int l = 0; l < lane.Count; l++)
        {
            int start = lane.Start(l);
            T total = T.Zero, sum = T.Zero;
            for (int k = 0, p = start; k < lane.Length; k++, p += lane.Inner)
            {
                if (nan == NanPolicy.Omit && T.IsNaN(src[p])) continue;
                T weight = weights[perElement ? p : k];
                total += weight;
                sum += weight * src[p];
            }
            T mean = sum / total, squares = T.Zero;
            for (int k = 0, p = start; k < lane.Length; k++, p += lane.Inner)
            {
                if (nan == NanPolicy.Omit && T.IsNaN(src[p])) continue;
                T d = src[p] - mean;
                squares += weights[perElement ? p : k] * d * d;
            }
            dst[l] = squares / total;
        }
    }

    // ------------------------------------------------------------------ co-moments

    /// <summary>Means, sums of squared deviations and sum of products of the pairs in which both values are finite, updated one pair at a
    /// time (Welford) in the order of pandas' <c>nancorr</c>.</summary>
    public static Comoments<T> Comoments<T>(ReadOnlySpan<T> x, ReadOnlySpan<T> y) where T : IFloatingPointIeee754<T>
    {
        if (x.Length != y.Length) throw new ArgumentException("x and y must have the same length.", nameof(y));
        long count = 0;
        T meanX = T.Zero, meanY = T.Zero, squaresX = T.Zero, squaresY = T.Zero, products = T.Zero;
        for (int i = 0; i < x.Length; i++)
        {
            if (!T.IsFinite(x[i]) || !T.IsFinite(y[i])) continue;
            count++;
            T dx = x[i] - meanX, dy = y[i] - meanY, weight = T.One / T.CreateChecked(count);
            meanX += weight * dx;
            meanY += weight * dy;
            squaresX += (x[i] - meanX) * dx;
            squaresY += (y[i] - meanY) * dy;
            products += (x[i] - meanX) * dy;
        }
        return new(count, meanX, meanY, squaresX, squaresY, products);
    }

    // ------------------------------------------------------------------ mode

    /// <summary>Most frequent value of each lane; the smallest of the tied values wins (MATLAB <c>mode</c>, <c>scipy.stats.mode</c>).
    /// <paramref name="counts"/> receives how many times it occurs (may be empty if not wanted). A lane with no value gives NaN and count 0.
    /// With <see cref="NanPolicy.Omit"/> NaNs are ignored; with <see cref="NanPolicy.Propagate"/> a lane containing NaN gives NaN and count 0
    /// (not verified against MATLAB, which ignores NaN, nor against SciPy). Sorts a copy of each lane.</summary>
    public static void Mode<T>(ReadOnlySpan<T> src, Lane lane, Span<T> values, Span<int> counts, NanPolicy nan)
        where T : IFloatingPointIeee754<T>
    {
        lane.CheckSource(src.Length, nameof(src));
        if (values.Length < lane.Count) throw new ArgumentException("Values is shorter than the number of lanes.", nameof(values));
        if (counts.Length != 0 && counts.Length < lane.Count) throw new ArgumentException("Counts must be empty or hold one entry per lane.", nameof(counts));
        if (lane.Count > 0 && src.Overlaps(values)) throw new ArgumentException("Destination must not overlap the source.", nameof(values));
        var buf = new T[lane.Length];
        for (int l = 0; l < lane.Count; l++)
        {
            int p = lane.Start(l), n = 0;
            bool hasNan = false;
            for (int k = 0; k < lane.Length; k++, p += lane.Inner)
            {
                T x = src[p];
                if (T.IsNaN(x)) { hasNan = true; continue; }
                buf[n++] = x;
            }
            T best = T.NaN;
            int bestCount = 0;
            if (n > 0 && !(hasNan && nan == NanPolicy.Propagate))
            {
                var s = buf.AsSpan(0, n);
                s.Sort();
                for (int i = 0; i < n;)
                {
                    int j = i + 1;
                    while (j < n && s[j] == s[i]) j++;
                    if (j - i > bestCount) { bestCount = j - i; best = s[i]; }   // strict >: the first (smallest) run wins ties
                    i = j;
                }
            }
            values[l] = best;
            if (counts.Length != 0) counts[l] = bestCount;
        }
    }

    // ------------------------------------------------------------------ histogram

    /// <summary>The number of counts <see cref="Histogram{T}"/> writes per lane for <paramref name="edgeCount"/> edges.</summary>
    public static int HistogramBins(int edgeCount, HistogramLastBin lastBin)
        => edgeCount < 1 ? throw new ArgumentOutOfRangeException(nameof(edgeCount))
         : lastBin == HistogramLastBin.ClosedInterval ? edgeCount - 1 : edgeCount;

    /// <summary>Counts of each lane in the bins given by <paramref name="edges"/>, which must be non-decreasing and not NaN. Bin <c>b</c> holds
    /// <c>edges[b] ≤ x &lt; edges[b+1]</c>; the last bin is as <paramref name="lastBin"/> says. Values outside the edges and NaN are not counted.
    /// Counts of lane <c>l</c> are written at <c>counts[l * bins + b]</c>, with <c>bins</c> from <see cref="HistogramBins"/>. Uses the edges
    /// themselves (binary search), so no floating-point bin-width arithmetic is involved. Weights are not supported.</summary>
    public static void Histogram<T>(ReadOnlySpan<T> src, Lane lane, ReadOnlySpan<T> edges, Span<long> counts, HistogramLastBin lastBin)
        where T : IFloatingPointIeee754<T>
    {
        lane.CheckSource(src.Length, nameof(src));
        int bins = HistogramBins(edges.Length, lastBin);
        for (int i = 0; i < edges.Length; i++)
        {
            if (T.IsNaN(edges[i])) throw new ArgumentException("Edges must not be NaN.", nameof(edges));
            if (i > 0 && edges[i] < edges[i - 1]) throw new ArgumentException("Edges must be non-decreasing.", nameof(edges));
        }
        if (counts.Length < checked(lane.Count * bins)) throw new ArgumentException("Counts is shorter than lanes × bins.", nameof(counts));
        counts.Slice(0, lane.Count * bins).Clear();
        if (edges.Length == 0) return;
        T first = edges[0], last = edges[^1];
        for (int l = 0; l < lane.Count; l++)
        {
            int p = lane.Start(l);
            int baseIndex = l * bins;
            for (int k = 0; k < lane.Length; k++, p += lane.Inner)
            {
                T x = src[p];
                if (T.IsNaN(x) || x < first || x > last) continue;
                if (x == last)
                {
                    if (lastBin == HistogramLastBin.ClosedInterval) { if (bins > 0) counts[baseIndex + bins - 1]++; }
                    else counts[baseIndex + bins - 1]++;
                    continue;
                }
                // greatest b with edges[b] <= x (x < last, so b < edges.Length - 1)
                int lo = 0, hi = edges.Length - 1;
                while (hi - lo > 1)
                {
                    int mid = (lo + hi) >>> 1;
                    if (edges[mid] <= x) lo = mid; else hi = mid;
                }
                counts[baseIndex + lo]++;
            }
        }
    }

    // ------------------------------------------------------------------ trapezoid and gradient

    /// <summary>Trapezoidal integral of each lane with a uniform spacing: the terms <c>dx·(y[k] + y[k+1])/2</c> are formed first and then
    /// added as <paramref name="method"/> says (NumPy's <c>trapezoid</c> adds them with its pairwise sum). A lane shorter than two samples gives 0.
    /// NaN propagates. Allocates one temporary buffer of one lane.</summary>
    public static void Trapezoid<T>(ReadOnlySpan<T> y, Lane lane, T dx, Span<T> dst, SumMethod method = SumMethod.Sequential)
        where T : IFloatingPointIeee754<T> => TrapezoidCore(y, lane, dx, default, dst, method);

    /// <summary>Trapezoidal integral of each lane over the sample positions <paramref name="x"/> (one per element of the lane, same for every lane):
    /// terms <c>(x[k+1] − x[k])·(y[k] + y[k+1])/2</c>. Otherwise as <see cref="Trapezoid{T}(ReadOnlySpan{T}, Lane, T, Span{T}, SumMethod)"/>.</summary>
    public static void Trapezoid<T>(ReadOnlySpan<T> y, Lane lane, ReadOnlySpan<T> x, Span<T> dst, SumMethod method = SumMethod.Sequential)
        where T : IFloatingPointIeee754<T>
    {
        if (x.Length != lane.Length) throw new ArgumentException("x must have one position per element of the lane.", nameof(x));
        TrapezoidCore(y, lane, T.Zero, x, dst, method);
    }

    static void TrapezoidCore<T>(ReadOnlySpan<T> y, Lane lane, T dx, ReadOnlySpan<T> x, Span<T> dst, SumMethod method) where T : IFloatingPointIeee754<T>
    {
        lane.CheckSource(y.Length, nameof(y));
        if (dst.Length < lane.Count) throw new ArgumentException("Destination is shorter than the number of lanes.", nameof(dst));
        if (lane.Count > 0 && y.Overlaps(dst)) throw new ArgumentException("Destination must not overlap the source.", nameof(dst));
        int terms = Math.Max(lane.Length - 1, 0);
        var buf = new T[terms];
        var one = new T[1];
        T two = T.CreateChecked(2);
        for (int l = 0; l < lane.Count; l++)
        {
            int p = lane.Start(l);
            for (int k = 0; k < terms; k++, p += lane.Inner)
            {
                T d = x.IsEmpty ? dx : x[k + 1] - x[k];
                buf[k] = d * (y[p] + y[p + lane.Inner]) / two;
            }
            if (terms == 0) { dst[l] = T.Zero; continue; }
            Reductions.Sum<T>(buf, Lane.Flat(terms), one, NanPolicy.Propagate, method);
            dst[l] = one[0];
        }
    }

    /// <summary>Numerical derivative along each lane for a uniform spacing <paramref name="h"/>, written with the layout of the source (NumPy's
    /// <c>gradient</c> with <c>edge_order=1</c>): central differences <c>(y[k+1] − y[k−1])/(2h)</c> inside, one-sided <c>(y[1] − y[0])/h</c> and
    /// <c>(y[n−1] − y[n−2])/h</c> at the ends. A lane needs at least two samples. NaN propagates to the outputs that use it. The destination may
    /// not overlap the source.</summary>
    public static void Gradient<T>(ReadOnlySpan<T> src, Lane lane, T h, Span<T> dst) where T : IFloatingPointIeee754<T>
        => GradientCore(src, lane, h, default, dst);

    /// <summary>Numerical derivative along each lane over non-uniform sample positions <paramref name="x"/> (strictly monotonic, one per element of the lane).
    /// Inside, the second-order formula of NumPy's <c>gradient</c>: with <c>d1 = x[k] − x[k−1]</c> and <c>d2 = x[k+1] − x[k]</c>,
    /// <c>−d2/(d1(d1+d2))·y[k−1] + (d2−d1)/(d1 d2)·y[k] + d1/(d2(d1+d2))·y[k+1]</c>; one-sided differences at the ends.</summary>
    public static void Gradient<T>(ReadOnlySpan<T> src, Lane lane, ReadOnlySpan<T> x, Span<T> dst, GradientScheme scheme = GradientScheme.SecondOrder) where T : IFloatingPointIeee754<T>
    {
        if (x.Length != lane.Length) throw new ArgumentException("x must have one position per element of the lane.", nameof(x));
        GradientCore(src, lane, T.Zero, x, dst, scheme);
    }

    static void GradientCore<T>(ReadOnlySpan<T> src, Lane lane, T h, ReadOnlySpan<T> x, Span<T> dst, GradientScheme scheme = GradientScheme.SecondOrder) where T : IFloatingPointIeee754<T>
    {
        lane.CheckSource(src.Length, nameof(src));
        if (lane.Count > 0 && lane.Length < 2) throw new ArgumentException("A gradient needs at least two samples per lane.", nameof(lane));
        if (dst.Length < lane.Total) throw new ArgumentException("Destination is shorter than the lane layout.", nameof(dst));
        if (lane.Total > 0 && src.Overlaps(dst)) throw new ArgumentException("Destination must not overlap the source.", nameof(dst));
        bool uniform = x.IsEmpty;
        T two = T.CreateChecked(2);
        for (int l = 0; l < lane.Count; l++)
        {
            int p0 = lane.Start(l), s = lane.Inner, n = lane.Length;
            dst[p0] = (src[p0 + s] - src[p0]) / Step(uniform, h, x, 0);
            dst[p0 + (n - 1) * s] = (src[p0 + (n - 1) * s] - src[p0 + (n - 2) * s]) / Step(uniform, h, x, n - 2);
            for (int k = 1; k < n - 1; k++)
            {
                int p = p0 + k * s;
                if (uniform) dst[p] = (src[p + s] - src[p - s]) / (two * h);
                else if (scheme == GradientScheme.Central) dst[p] = (src[p + s] - src[p - s]) / (x[k + 1] - x[k - 1]);
                else
                {
                    T d1 = x[k] - x[k - 1], d2 = x[k + 1] - x[k];
                    T a = -d2 / (d1 * (d1 + d2)), b = (d2 - d1) / (d1 * d2), c = d1 / (d2 * (d1 + d2));
                    dst[p] = a * src[p - s] + b * src[p] + c * src[p + s];
                }
            }
        }
    }
}
