// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;

namespace MathemaSharp.Learning;

/// <summary>
/// Exact greedy growth of one tree from the first (g) and second (h) derivatives of a loss (Chen and Guestrin, 2016, algorithms 1 and 3).
/// Every boundary between two different values of every feature is tried, with the missing rows sent to the right and then to the left.
/// Among equal gains the lowest feature, then the lowest threshold, then "missing to the right" wins: the result is deterministic. Two features that cut the rows
/// of a small node in the same way have equal gains in exact arithmetic, but the last bit of the sums may choose between them, so it can change with the number format.
/// The rows of a node are a range of each feature's sorted order; a split partitions every range and keeps its order, so nothing is sorted again.
/// </summary>
internal sealed class TreeBuilder<T> where T : IFloatingPointIeee754<T>
{
    readonly record struct Split(int Feature, T Threshold, bool MissingLeft, T Gain);

    readonly Table<T> table;
    readonly TreeOptions<T> options;
    readonly T[] g, h;
    readonly int[] features;
    readonly Func<ReadOnlyMemory<int>, T>? leafValue;
    readonly int[] rows;          // rows of the tree, grouped by node, ascending inside a node
    readonly int[][] present;     // per used feature: as rows, sorted by value
    readonly int[][] missing;
    readonly int[] scratch;
    readonly bool[] goesLeft;
    readonly List<TreeNode<T>> nodes = [];
    static readonly T RoundOff = T.CreateChecked(32) * (T.BitIncrement(T.One) - T.One);

    /// <summary><paramref name="sample"/> and <paramref name="featureSample"/> are the rows and features to use, ascending (null = all);
    /// <paramref name="leafValue"/> gives the value of a leaf from its rows (null = the Newton step −G/(H+λ)).</summary>
    public TreeBuilder(Table<T> table, TreeOptions<T> options, T[] g, T[] h, int[]? sample, int[]? featureSample, Func<ReadOnlyMemory<int>, T>? leafValue)
    {
        this.table = table; this.options = options; this.g = g; this.h = h; this.leafValue = leafValue;
        features = featureSample ?? Enumerable.Range(0, table.Features).ToArray();
        rows = sample is null ? Enumerable.Range(0, table.Rows).ToArray() : (int[])sample.Clone();
        present = new int[features.Length][];
        missing = new int[features.Length][];
        bool[]? used = null;
        if (sample is not null) { used = new bool[table.Rows]; foreach (int r in sample) used[r] = true; }
        for (int k = 0; k < features.Length; k++)
        {
            int[] p = table.Present[features[k]], m = table.Missing[features[k]];
            present[k] = used is null ? (int[])p.Clone() : Array.FindAll(p, r => used[r]);
            missing[k] = used is null ? (int[])m.Clone() : Array.FindAll(m, r => used[r]);
        }
        scratch = new int[rows.Length];
        goesLeft = new bool[table.Rows];
    }

    public RegressionTree<T> Build()
    {
        var starts = new int[features.Length];
        var ends = new int[features.Length];
        for (int k = 0; k < features.Length; k++) ends[k] = present[k].Length;
        Grow(0, rows.Length, starts, ends, 0);
        return new RegressionTree<T>(nodes.ToArray(), table.Features);
    }

    /// <summary>Adds the subtree of a node: rows [start, end), and [pStart[k], pEnd[k]) of each sorted feature. The missing rows of feature k
    /// are the complement, at [start − pStart[k], end − pEnd[k]) of <c>missing[k]</c>, because both arrays are partitioned by the same nodes in the same order.</summary>
    int Grow(int start, int end, int[] pStart, int[] pEnd, int depth)
    {
        int index = nodes.Count, count = end - start;
        T sumG = T.Zero, sumH = T.Zero;
        for (int i = start; i < end; i++) { sumG += g[rows[i]]; sumH += h[rows[i]]; }
        nodes.Add(default);

        Split? best = depth < options.MaxDepth && count >= 2 * (long)options.MinSamplesLeaf ? FindSplit(start, end, pStart, pEnd, sumG, sumH) : null;
        if (best is { } s)
        {
            T[] column = table.Columns[s.Feature];
            for (int i = start; i < end; i++)
            {
                T x = column[rows[i]];
                goesLeft[rows[i]] = T.IsNaN(x) ? s.MissingLeft : x <= s.Threshold;
            }
            int middle = Partition(rows, start, end);
            var pMiddle = new int[features.Length];
            for (int k = 0; k < features.Length; k++)
            {
                pMiddle[k] = Partition(present[k], pStart[k], pEnd[k]);
                Partition(missing[k], start - pStart[k], end - pEnd[k]);
            }
            int left = Grow(start, middle, pStart, pMiddle, depth + 1);
            int right = Grow(middle, end, pMiddle, pEnd, depth + 1);
            if (!(nodes[left].IsLeaf && nodes[right].IsLeaf && s.Gain < options.MinSplitGain))
            {
                nodes[index] = new(s.Feature, s.Threshold, s.MissingLeft, left, right, T.Zero, s.Gain, count);
                return index;
            }
            nodes.RemoveRange(index + 1, nodes.Count - index - 1);
            Array.Sort(rows, start, count);   // a leaf sees its rows in the same order whether it was split or not
        }
        T value = leafValue is null ? Weight(sumG, sumH) : leafValue(rows.AsMemory(start, count));
        nodes[index] = new(-1, T.Zero, false, -1, -1, value, T.Zero, count);
        return index;
    }

    /// <summary>Stable partition of a range by <see cref="goesLeft"/>; returns the start of the right part.</summary>
    int Partition(int[] a, int start, int end)
    {
        int w = start, r = 0;
        for (int i = start; i < end; i++)
            if (goesLeft[a[i]]) a[w++] = a[i]; else scratch[r++] = a[i];
        Array.Copy(scratch, 0, a, w, r);
        return w;
    }

    T Weight(T sumG, T sumH) { T d = sumH + options.L2; return d > T.Zero ? -sumG / d : T.Zero; }

    T Score(T sumG, T sumH) { T d = sumH + options.L2; return d > T.Zero ? sumG * sumG / d : T.Zero; }

    Split? FindSplit(int start, int end, int[] pStart, int[] pEnd, T sumG, T sumH)
    {
        Split? best = null;
        int count = end - start;
        T parent = Score(sumG, sumH);
        for (int k = 0; k < features.Length; k++)
        {
            int[] order = present[k];
            int from = pStart[k], to = pEnd[k], missingCount = count - (to - from);
            T[] column = table.Columns[features[k]];
            T missingG = T.Zero, missingH = T.Zero;
            for (int i = start - from; i < end - to; i++) { missingG += g[missing[k][i]]; missingH += h[missing[k][i]]; }

            T leftG = T.Zero, leftH = T.Zero;
            for (int i = from; i < to; i++)
            {
                int row = order[i];
                leftG += g[row]; leftH += h[row];
                int leftCount = i - from + 1;
                if (i + 1 < to)
                {
                    T low = column[row], high = column[order[i + 1]];
                    if (low == high) continue;
                    T threshold = Midpoint(low, high);
                    Try(threshold, false, leftG, leftH, leftCount);
                    if (missingCount > 0) Try(threshold, true, leftG + missingG, leftH + missingH, leftCount + missingCount);
                }
                else if (missingCount > 0)
                    // every value to the left, the missing ones to the right: +∞, so that a larger value seen later still goes with the values
                    Try(T.PositiveInfinity, false, leftG, leftH, leftCount);
            }

            void Try(T threshold, bool missingLeft, T gl, T hl, int nl)
            {
                int nr = count - nl;
                if (nl < options.MinSamplesLeaf || nr < options.MinSamplesLeaf) return;
                T gr = sumG - gl, hr = sumH - hl;
                if (hl < options.MinChildWeight || hr < options.MinChildWeight) return;
                T children = Score(gl, hl) + Score(gr, hr);
                T gain = children - parent;
                // a gain within the rounding error of its terms is no gain: without this, constant nodes would split
                if (!(gain > RoundOff * children)) return;
                if (best is null || gain > best.Value.Gain) best = new(features[k], threshold, missingLeft, gain);
            }
        }
        return best;
    }

    static T Midpoint(T low, T high)
    {
        T two = T.One + T.One, middle = (low + high) / two;
        if (!T.IsFinite(middle)) middle = low / two + high / two;
        return middle >= low && middle < high ? middle : low;   // adjacent numbers: the midpoint may round up to high
    }
}
