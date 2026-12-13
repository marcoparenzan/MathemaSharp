// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;

namespace MathemaSharp.Kernels;

/// <summary>Reductions over sliding windows and exponentially weighted statistics, with the algorithms of pandas 3.0
/// (<c>_libs/window/aggregations.pyx</c>, BSD-3-Clause), so that <see cref="double"/> results are the same bit for bit.</summary>
/// <remarks>Window <c>i</c> is <c>src[start[i] .. end[i])</c>. Neither bound may decrease from one window to the next: rolling, expanding and
/// time-based windows all satisfy this. A NaN is not an observation; callers that treat infinities as missing replace them first.
/// <c>minCount</c> is the number of observations a window needs for a result, which is otherwise NaN.</remarks>
public static class Windows
{
    static void Check<T>(ReadOnlySpan<T> src, ReadOnlySpan<int> start, ReadOnlySpan<int> end, Span<T> dst)
    {
        if (end.Length != start.Length || dst.Length != start.Length) throw new ArgumentException("start, end and dst must have the same length.");
        for (int i = 0; i < start.Length; i++)
            if (start[i] < 0 || end[i] < start[i] || end[i] > src.Length || (i > 0 && (start[i] < start[i - 1] || end[i] < end[i - 1])))
                throw new ArgumentException($"Window {i} is out of range or moves backwards.");
    }

    /// <summary>A window shares nothing with the one before it, so it is computed from scratch.</summary>
    static bool Restart(int i, ReadOnlySpan<int> start, ReadOnlySpan<int> end) => i == 0 || start[i] >= end[i - 1];

    /// <summary>Number of observations. <paramref name="minCount"/> counts positions here, not observations, as pandas does.</summary>
    public static void Count<T>(ReadOnlySpan<T> src, ReadOnlySpan<int> start, ReadOnlySpan<int> end, int minCount, Span<T> dst) where T : IFloatingPointIeee754<T>
    {
        Check(src, start, end, dst);
        int count = 0;
        for (int i = 0; i < start.Length; i++)
        {
            if (Restart(i, start, end))
            {
                count = 0;
                for (int j = start[i]; j < end[i]; j++) if (!T.IsNaN(src[j])) count++;
            }
            else
            {
                for (int j = start[i - 1]; j < start[i]; j++) if (!T.IsNaN(src[j])) count--;
                for (int j = end[i - 1]; j < end[i]; j++) if (!T.IsNaN(src[j])) count++;
            }
            dst[i] = end[i] - start[i] >= minCount ? T.CreateChecked(count) : T.NaN;
        }
    }

    // ------------------------------------------------------------------ sum and mean

    /// <summary>A compensated (Kahan) running sum that also knows how many values it holds, how many are negative and whether the last
    /// ones are all equal, which pandas uses to remove rounding residue.</summary>
    struct RunningSum<T> where T : IFloatingPointIeee754<T>
    {
        public T Sum, Previous;
        T addCompensation, removeCompensation;
        public int Count, Negative, Same;

        public static RunningSum<T> Empty => new() { Sum = T.Zero, addCompensation = T.Zero, removeCompensation = T.Zero, Previous = T.NaN };

        public void Add(T value)
        {
            if (T.IsNaN(value)) return;
            Count++;
            T y = value - addCompensation, t = Sum + y;
            addCompensation = t - Sum - y;
            Sum = t;
            if (T.IsNegative(value)) Negative++;
            Same = value == Previous ? Same + 1 : 1;
            Previous = value;
        }

        public void Remove(T value)
        {
            if (T.IsNaN(value)) return;
            Count--;
            T y = -value - removeCompensation, t = Sum + y;
            removeCompensation = t - Sum - y;
            Sum = t;
            if (T.IsNegative(value)) Negative--;
        }

        public void Move(ReadOnlySpan<T> src, ReadOnlySpan<int> start, ReadOnlySpan<int> end, int i)
        {
            if (Restart(i, start, end))
            {
                this = Empty;
                for (int j = start[i]; j < end[i]; j++) Add(src[j]);
                return;
            }
            for (int j = start[i - 1]; j < start[i]; j++) Remove(src[j]);
            for (int j = end[i - 1]; j < end[i]; j++) Add(src[j]);
        }
    }

    public static void Sum<T>(ReadOnlySpan<T> src, ReadOnlySpan<int> start, ReadOnlySpan<int> end, int minCount, Span<T> dst) where T : IFloatingPointIeee754<T>
    {
        Check(src, start, end, dst);
        var sum = RunningSum<T>.Empty;
        for (int i = 0; i < start.Length; i++)
        {
            sum.Move(src, start, end, i);
            dst[i] = sum.Count == 0 && minCount == 0 ? T.Zero
                : sum.Count < minCount ? T.NaN
                : sum.Same >= sum.Count ? sum.Previous * T.CreateChecked(sum.Count)
                : sum.Sum;
        }
    }

    public static void Mean<T>(ReadOnlySpan<T> src, ReadOnlySpan<int> start, ReadOnlySpan<int> end, int minCount, Span<T> dst) where T : IFloatingPointIeee754<T>
    {
        Check(src, start, end, dst);
        var sum = RunningSum<T>.Empty;
        for (int i = 0; i < start.Length; i++)
        {
            sum.Move(src, start, end, i);
            if (sum.Count < minCount || sum.Count == 0) { dst[i] = T.NaN; continue; }
            T mean = sum.Sum / T.CreateChecked(sum.Count);
            if (sum.Same >= sum.Count) mean = sum.Previous;
            else if (sum.Negative == 0 && mean < T.Zero) mean = T.Zero;
            else if (sum.Negative == sum.Count && mean > T.Zero) mean = T.Zero;
            dst[i] = mean;
        }
    }

    // ------------------------------------------------------------------ variance

    /// <summary>Welford's online variance with Kahan compensation. <see cref="Unstable"/> is raised when an update cancels almost all of the
    /// sum of squares, and the window is then computed again from scratch.</summary>
    struct RunningVariance<T> where T : IFloatingPointIeee754<T>
    {
        static readonly T Tolerance = (T.BitIncrement(T.One) - T.One) * T.CreateChecked(1000);

        public T Mean, SumSquares;
        T addCompensation, removeCompensation;
        public int Count;
        public bool Unstable;

        public static RunningVariance<T> Empty => new() { Mean = T.Zero, SumSquares = T.Zero, addCompensation = T.Zero, removeCompensation = T.Zero };

        public void Add(T value)
        {
            if (T.IsNaN(value)) return;
            T before = SumSquares;
            Count++;
            T previousMean = Mean - addCompensation;
            T y = value - addCompensation, t = y - Mean;
            addCompensation = t + Mean - y;
            Mean += t / T.CreateChecked(Count);
            SumSquares += (value - previousMean) * (value - Mean);
            if (before * Tolerance > SumSquares) Unstable = true;
        }

        public void Remove(T value)
        {
            if (T.IsNaN(value)) return;
            T before = SumSquares;
            Count--;
            if (Count == 0) { Mean = T.Zero; SumSquares = T.Zero; Unstable = false; return; }
            T previousMean = Mean - removeCompensation;
            T y = value - removeCompensation, t = y - Mean;
            removeCompensation = t + Mean - y;
            Mean -= t / T.CreateChecked(Count);
            SumSquares -= (value - previousMean) * (value - Mean);
            if (before * Tolerance > SumSquares) Unstable = true;
        }
    }

    /// <summary>Variance with divisor <c>n − ddof</c>. A window needs at least one observation and more than <paramref name="ddof"/> of them.</summary>
    public static void Variance<T>(ReadOnlySpan<T> src, ReadOnlySpan<int> start, ReadOnlySpan<int> end, int minCount, int ddof, Span<T> dst) where T : IFloatingPointIeee754<T>
    {
        Check(src, start, end, dst);
        minCount = Math.Max(minCount, 1);
        var state = RunningVariance<T>.Empty;
        for (int i = 0; i < start.Length; i++)
        {
            bool restart = Restart(i, start, end);
            if (!restart)
            {
                for (int j = start[i - 1]; j < start[i]; j++) state.Remove(src[j]);
                for (int j = end[i - 1]; j < end[i]; j++) state.Add(src[j]);
            }
            if (restart || state.Unstable)
            {
                state = RunningVariance<T>.Empty;
                for (int j = start[i]; j < end[i]; j++) state.Add(src[j]);
                state.Unstable = false;
            }
            dst[i] = state.Count >= minCount && state.Count > ddof ? state.SumSquares / T.CreateChecked(state.Count - ddof) : T.NaN;
        }
    }

    // ------------------------------------------------------------------ order statistics

    public static void Max<T>(ReadOnlySpan<T> src, ReadOnlySpan<int> start, ReadOnlySpan<int> end, int minCount, Span<T> dst) where T : IFloatingPointIeee754<T>
        => Extreme(src, start, end, minCount, dst, max: true);

    public static void Min<T>(ReadOnlySpan<T> src, ReadOnlySpan<int> start, ReadOnlySpan<int> end, int minCount, Span<T> dst) where T : IFloatingPointIeee754<T>
        => Extreme(src, start, end, minCount, dst, max: false);

    /// <summary>A monotonic queue of candidate positions, linear in the length of the input. Among equal values the latest one is kept.</summary>
    static void Extreme<T>(ReadOnlySpan<T> src, ReadOnlySpan<int> start, ReadOnlySpan<int> end, int minCount, Span<T> dst, bool max) where T : IFloatingPointIeee754<T>
    {
        Check(src, start, end, dst);
        minCount = Math.Max(minCount, 1);
        var queue = new int[src.Length];
        int head = 0, tail = 0, next = 0, count = 0;
        for (int i = 0; i < start.Length; i++)
        {
            if (Restart(i, start, end)) { head = tail = count = 0; next = start[i]; }
            else for (int j = start[i - 1]; j < start[i]; j++) if (!T.IsNaN(src[j])) count--;
            for (; next < end[i]; next++)
            {
                T value = src[next];
                if (T.IsNaN(value)) continue;
                count++;
                while (tail > head && (max ? value >= src[queue[tail - 1]] : value <= src[queue[tail - 1]])) tail--;
                queue[tail++] = next;
            }
            while (head < tail && queue[head] < start[i]) head++;
            dst[i] = head < tail && count >= minCount ? src[queue[head]] : T.NaN;
        }
    }

    /// <summary>Median: the window is kept sorted, equal values in the order they arrived; an even count averages the two middle values.</summary>
    public static void Median<T>(ReadOnlySpan<T> src, ReadOnlySpan<int> start, ReadOnlySpan<int> end, int minCount, Span<T> dst) where T : IFloatingPointIeee754<T>
    {
        Check(src, start, end, dst);
        var sorted = new T[src.Length];
        int count = 0;
        for (int i = 0; i < start.Length; i++)
        {
            int from = start[i];
            if (Restart(i, start, end)) count = 0;
            else
            {
                for (int j = start[i - 1]; j < start[i]; j++) if (!T.IsNaN(src[j])) Take(sorted, ref count, src[j]);
                from = end[i - 1];
            }
            for (int j = from; j < end[i]; j++) if (!T.IsNaN(src[j])) Put(sorted, ref count, src[j]);
            dst[i] = count == 0 || count < minCount ? T.NaN
                : (count & 1) == 1 ? sorted[count / 2]
                : (sorted[count / 2 - 1] + sorted[count / 2]) / T.CreateChecked(2);
        }

        static void Put(T[] sorted, ref int count, T value)
        {
            int lo = 0, hi = count;
            while (lo < hi) { int mid = (lo + hi) >>> 1; if (sorted[mid] <= value) lo = mid + 1; else hi = mid; }
            Array.Copy(sorted, lo, sorted, lo + 1, count - lo);
            sorted[lo] = value;
            count++;
        }

        static void Take(T[] sorted, ref int count, T value)
        {
            int lo = 0, hi = count;
            while (lo < hi) { int mid = (lo + hi) >>> 1; if (sorted[mid] < value) lo = mid + 1; else hi = mid; }
            Array.Copy(sorted, lo + 1, sorted, lo, count - lo - 1);
            count--;
        }
    }

    // ------------------------------------------------------------------ exponentially weighted

    /// <summary>Exponentially weighted mean with smoothing factor <paramref name="alpha"/> in (0, 1]. With <c>adjust</c> all the past weights
    /// are used, without it the mean recurs as <c>y = (1 − α)·y + α·x</c>; with <c>ignoreNa</c> a missing value does not age the weights.</summary>
    public static void ExponentialMean<T>(ReadOnlySpan<T> src, T alpha, bool adjust, bool ignoreNa, int minCount, Span<T> dst) where T : IFloatingPointIeee754<T>
    {
        if (dst.Length != src.Length) throw new ArgumentException("src and dst must have the same length.");
        if (src.IsEmpty) return;
        minCount = Math.Max(minCount, 1);
        T decay = T.One - alpha, newWeight = adjust ? T.One : alpha, oldWeight = T.One;
        bool halfAlpha = alpha == T.CreateChecked(0.5);
        T mean = src[0];
        int count = T.IsNaN(mean) ? 0 : 1;
        dst[0] = count >= minCount ? mean : T.NaN;
        for (int i = 1; i < src.Length; i++)
        {
            T value = src[i];
            bool observed = !T.IsNaN(value);
            if (observed) count++;
            if (!T.IsNaN(mean))
            {
                if (observed || !ignoreNa)
                {
                    oldWeight *= decay;
                    if (observed)
                    {
                        if (mean != value)
                        {
                            if (!adjust && halfAlpha) newWeight = T.One - oldWeight;   // pandas: centre of mass 1
                            mean = (oldWeight * mean + newWeight * value) / (oldWeight + newWeight);
                        }
                        oldWeight = adjust ? oldWeight + newWeight : T.One;
                    }
                }
            }
            else if (observed) mean = value;
            dst[i] = count >= minCount ? mean : T.NaN;
        }
    }

    /// <summary>Exponentially weighted covariance of two series; a position counts only when both have a value.
    /// With the same series twice it is the variance. With <c>bias</c> the weighted sum is divided by the sum of the weights, without it the
    /// reliability correction for unequal weights applies.</summary>
    public static void ExponentialCovariance<T>(ReadOnlySpan<T> x, ReadOnlySpan<T> y, T alpha, bool adjust, bool ignoreNa, bool bias, int minCount, Span<T> dst)
        where T : IFloatingPointIeee754<T>
    {
        if (y.Length != x.Length || dst.Length != x.Length) throw new ArgumentException("x, y and dst must have the same length.");
        if (x.IsEmpty) return;
        minCount = Math.Max(minCount, 1);
        T decay = T.One - alpha, newWeight = adjust ? T.One : alpha, oldWeight = T.One;
        T sumWeights = T.One, sumSquaredWeights = T.One, covariance = T.Zero;
        T meanX = x[0], meanY = y[0];
        bool observed = !T.IsNaN(meanX) && !T.IsNaN(meanY);
        int count = observed ? 1 : 0;
        if (!observed) meanX = meanY = T.NaN;
        dst[0] = count >= minCount && bias ? T.Zero : T.NaN;
        for (int i = 1; i < x.Length; i++)
        {
            T valueX = x[i], valueY = y[i];
            observed = !T.IsNaN(valueX) && !T.IsNaN(valueY);
            if (observed) count++;
            if (!T.IsNaN(meanX))
            {
                if (observed || !ignoreNa)
                {
                    sumWeights *= decay;
                    sumSquaredWeights *= decay * decay;
                    oldWeight *= decay;
                    if (observed)
                    {
                        T oldMeanX = meanX, oldMeanY = meanY;
                        if (meanX != valueX) meanX = (oldWeight * oldMeanX + newWeight * valueX) / (oldWeight + newWeight);
                        if (meanY != valueY) meanY = (oldWeight * oldMeanY + newWeight * valueY) / (oldWeight + newWeight);
                        covariance = (oldWeight * (covariance + (oldMeanX - meanX) * (oldMeanY - meanY))
                            + newWeight * ((valueX - meanX) * (valueY - meanY))) / (oldWeight + newWeight);
                        sumWeights += newWeight;
                        sumSquaredWeights += newWeight * newWeight;
                        oldWeight += newWeight;
                        if (!adjust)
                        {
                            sumWeights /= oldWeight;
                            sumSquaredWeights /= oldWeight * oldWeight;
                            oldWeight = T.One;
                        }
                    }
                }
            }
            else if (observed) { meanX = valueX; meanY = valueY; }
            if (count < minCount) dst[i] = T.NaN;
            else if (bias) dst[i] = covariance;
            else
            {
                T numerator = sumWeights * sumWeights, denominator = numerator - sumSquaredWeights;
                dst[i] = denominator > T.Zero ? numerator / denominator * covariance : T.NaN;
            }
        }
    }
}
