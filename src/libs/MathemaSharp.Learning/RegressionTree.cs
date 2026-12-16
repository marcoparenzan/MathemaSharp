// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using MathemaSharp.Arrays;

namespace MathemaSharp.Learning;

/// <summary>The limits on the growth of a single tree.</summary>
public sealed record TreeOptions<T> where T : IFloatingPointIeee754<T>
{
    /// <summary>Longest path from the root to a leaf, in splits. 0 gives a single leaf.</summary>
    public int MaxDepth { get; init; } = 3;

    /// <summary>Fewest training rows in a leaf.</summary>
    public int MinSamplesLeaf { get; init; } = 1;

    /// <summary>Smallest sum of second derivatives in a leaf (with the squared error it is a number of rows).</summary>
    public T MinChildWeight { get; init; } = T.Zero;

    /// <summary>λ ≥ 0: L2 penalty on the leaf values. It shrinks the leaves with little evidence towards zero.</summary>
    public T L2 { get; init; } = T.Zero;

    /// <summary>γ ≥ 0: a split between two leaves is removed, from the bottom up, when its gain is below this value.
    /// The gain is G_L²/(H_L+λ) + G_R²/(H_R+λ) − G²/(H+λ), without the factor ½ (the convention of XGBoost).</summary>
    public T MinSplitGain { get; init; } = T.Zero;

    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegative(MaxDepth);
        ArgumentOutOfRangeException.ThrowIfLessThan(MinSamplesLeaf, 1);
        if (!T.IsFinite(MinChildWeight) || MinChildWeight < T.Zero) throw new ArgumentOutOfRangeException(nameof(MinChildWeight));
        if (!T.IsFinite(L2) || L2 < T.Zero) throw new ArgumentOutOfRangeException(nameof(L2));
        if (!T.IsFinite(MinSplitGain) || MinSplitGain < T.Zero) throw new ArgumentOutOfRangeException(nameof(MinSplitGain));
    }
}

/// <summary>A node of a <see cref="RegressionTree{T}"/>. In a leaf <c>Feature</c> is −1 and <c>Value</c> is the output.
/// In a split the row goes left when <c>x[Feature] ≤ Threshold</c>, right when greater, and where <c>MissingLeft</c> says when it is NaN.
/// A threshold of +∞ separates the rows with a value (left) from the missing ones (right). When no training row of the node was missing, NaN goes right.</summary>
public readonly record struct TreeNode<T>(int Feature, T Threshold, bool MissingLeft, int Left, int Right, T Value, T Gain, int Samples)
{
    public bool IsLeaf => Feature < 0;
}

/// <summary>A binary tree with a constant in each leaf. Node 0 is the root. A tree does not extrapolate: its outputs are the leaf values and nothing else.</summary>
public sealed partial class RegressionTree<T> where T : IFloatingPointIeee754<T>
{
    readonly TreeNode<T>[] nodes;

    internal RegressionTree(TreeNode<T>[] nodes, int featureCount) { this.nodes = nodes; FeatureCount = featureCount; }

    public int FeatureCount { get; }

    public ReadOnlySpan<TreeNode<T>> Nodes => nodes;

    public int LeafCount => nodes.Count(n => n.IsLeaf);

    /// <summary>The output for one row. NaN means "missing"; infinities are compared as numbers.</summary>
    public T Predict(ReadOnlySpan<T> row)
    {
        if (row.Length != FeatureCount) throw new ArgumentException("The row must have one value per feature.", nameof(row));
        int i = 0;
        while (true)
        {
            ref readonly var n = ref nodes[i];
            if (n.IsLeaf) return n.Value;
            T x = row[n.Feature];
            i = (T.IsNaN(x) ? n.MissingLeft : x <= n.Threshold) ? n.Left : n.Right;
        }
    }

    public T[] Predict(NDArray<T> x) => Table.PredictRows(x, FeatureCount, Predict);
}

/// <summary>Fits a single tree.</summary>
public static class RegressionTree
{
    /// <summary>The least-squares regression tree (CART): each split is the one that reduces the squared error most, each leaf is the mean of its rows
    /// (shrunk by <c>n/(n+λ)</c> when <see cref="TreeOptions{T}.L2"/> is positive). Rows of <paramref name="x"/> are observations, columns are features; NaN is a missing value.</summary>
    public static RegressionTree<T> Fit<T>(NDArray<T> x, ReadOnlySpan<T> y, TreeOptions<T>? options = null) where T : IFloatingPointIeee754<T>
    {
        options ??= new();
        options.Validate();
        x = Table.Rows(x);
        Table.Check(x, y);
        var table = new Table<T>(x);
        // gradient of ½(y − f)² at f = 0: the Newton step −G/H is then the mean of y
        var g = new T[y.Length];
        var h = new T[y.Length];
        for (int i = 0; i < g.Length; i++) { g[i] = -y[i]; h[i] = T.One; }
        return new TreeBuilder<T>(table, options, g, h, null, null, null).Build();
    }
}
