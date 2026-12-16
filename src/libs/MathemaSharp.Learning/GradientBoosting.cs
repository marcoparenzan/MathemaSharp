// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using MathemaSharp.Arrays;
using MathemaSharp.Kernels;

namespace MathemaSharp.Learning;

/// <summary>What a boosted model minimises.</summary>
public enum BoostingLoss
{
    /// <summary>½(y − f)²: the model estimates the conditional mean.</summary>
    SquaredError,

    /// <summary>Log-loss of a 0/1 target, f being the log-odds: the model estimates a probability.</summary>
    Logistic,

    /// <summary>Pinball loss at <see cref="BoostingOptions{T}.QuantileLevel"/>: the model estimates a conditional quantile.</summary>
    Quantile,
}

/// <summary>Options of <see cref="GradientBoosting"/>.</summary>
public sealed record BoostingOptions<T> where T : IFloatingPointIeee754<T>
{
    public BoostingLoss Loss { get; init; } = BoostingLoss.SquaredError;

    /// <summary>Level p in (0, 1) of the quantile loss.</summary>
    public T QuantileLevel { get; init; } = T.One / T.CreateChecked(2);

    /// <summary>Number of trees (the largest number, with early stopping).</summary>
    public int Rounds { get; init; } = 100;

    /// <summary>Shrinkage in (0, 1]: the fraction of each tree that is added to the model.</summary>
    public T LearningRate { get; init; } = T.One / T.CreateChecked(10);

    /// <summary>Growth of each tree. The default penalises the leaves with λ = 1. With the quantile loss λ acts on the splits only: the leaf values are quantiles of residuals.</summary>
    public TreeOptions<T> Tree { get; init; } = new() { L2 = T.One };

    /// <summary>Fraction of the rows, drawn without replacement, seen by each tree.</summary>
    public T RowFraction { get; init; } = T.One;

    /// <summary>Fraction of the features seen by each tree.</summary>
    public T FeatureFraction { get; init; } = T.One;

    /// <summary>Seed of the two draws. Same seed, data and options: same model.</summary>
    public int Seed { get; init; }

    /// <summary>With a validation set: stop after this many rounds without improvement and keep the best round. 0 = never stop, keep every tree.</summary>
    public int EarlyStoppingRounds { get; init; }

    /// <summary>Starting score (log-odds for the logistic loss). NaN (the default): the best constant, i.e. the mean, the log-odds of the mean, or the quantile of the targets.</summary>
    public T InitialScore { get; init; } = T.NaN;

    internal void Validate()
    {
        if (!Enum.IsDefined(Loss)) throw new ArgumentOutOfRangeException(nameof(Loss));
        if (!(QuantileLevel > T.Zero && QuantileLevel < T.One)) throw new ArgumentOutOfRangeException(nameof(QuantileLevel), "A level in (0, 1) is expected.");
        ArgumentOutOfRangeException.ThrowIfNegative(Rounds);
        if (!(LearningRate > T.Zero && LearningRate <= T.One)) throw new ArgumentOutOfRangeException(nameof(LearningRate));
        ArgumentNullException.ThrowIfNull(Tree);
        Tree.Validate();
        if (!(RowFraction > T.Zero && RowFraction <= T.One)) throw new ArgumentOutOfRangeException(nameof(RowFraction));
        if (!(FeatureFraction > T.Zero && FeatureFraction <= T.One)) throw new ArgumentOutOfRangeException(nameof(FeatureFraction));
        ArgumentOutOfRangeException.ThrowIfNegative(EarlyStoppingRounds);
        if (T.IsInfinity(InitialScore)) throw new ArgumentOutOfRangeException(nameof(InitialScore));
    }
}

/// <summary>A fitted sum of trees: score(x) = initial + learning rate · Σ treeᵢ(x).</summary>
public sealed partial class BoostedTrees<T> where T : IFloatingPointIeee754<T>
{
    readonly RegressionTree<T>[] trees;

    internal BoostedTrees(RegressionTree<T>[] trees, int featureCount, BoostingLoss loss, T initialScore, T learningRate, T[] trainingLoss, T[] validationLoss)
    {
        this.trees = trees; FeatureCount = featureCount; Loss = loss; InitialScore = initialScore; LearningRate = learningRate;
        TrainingLoss = trainingLoss; ValidationLoss = validationLoss;
    }

    public int FeatureCount { get; }
    public BoostingLoss Loss { get; }
    public T InitialScore { get; }
    public T LearningRate { get; }

    /// <summary>The trees of the model: with early stopping, only those up to the best round.</summary>
    public IReadOnlyList<RegressionTree<T>> Trees => trees;

    /// <summary>Mean loss on the training set before the first tree (element 0) and after each round that was run, also those discarded by early stopping.</summary>
    public IReadOnlyList<T> TrainingLoss { get; }

    /// <summary>The same on the validation set; empty without one.</summary>
    public IReadOnlyList<T> ValidationLoss { get; }

    /// <summary>The sum of the trees: the log-odds for the logistic loss, the prediction itself for the others.</summary>
    public T Score(ReadOnlySpan<T> row)
    {
        if (row.Length != FeatureCount) throw new ArgumentException("The row must have one value per feature.", nameof(row));
        T s = InitialScore;
        foreach (var tree in trees) s += LearningRate * tree.Predict(row);
        return s;
    }

    /// <summary>The prediction: a probability for the logistic loss, a mean or a quantile for the others.</summary>
    public T Predict(ReadOnlySpan<T> row) => Loss == BoostingLoss.Logistic ? GradientBoosting.Sigmoid(Score(row)) : Score(row);

    public T[] Predict(NDArray<T> x) => Table.PredictRows(x, FeatureCount, Predict);

    public T[] Score(NDArray<T> x) => Table.PredictRows(x, FeatureCount, Score);

    /// <summary>For each feature, the sum of the gains of its splits divided by the total (all zeros without splits).
    /// It says what the model used, not what causes the target, and correlated features share it arbitrarily.</summary>
    public T[] GainImportance()
    {
        var gain = new T[FeatureCount];
        Array.Fill(gain, T.Zero);
        T total = T.Zero;
        foreach (var tree in trees)
            foreach (var n in tree.Nodes)
                if (!n.IsLeaf) { gain[n.Feature] += n.Gain; total += n.Gain; }
        if (total > T.Zero) for (int f = 0; f < gain.Length; f++) gain[f] /= total;
        return gain;
    }
}

/// <summary>
/// Gradient boosting of regression trees (Friedman, 2001) with the second-order, regularised split criterion of XGBoost (Chen and Guestrin, 2016) and exact greedy search:
/// each tree is fitted to the derivatives of the loss at the current model, so it corrects what the previous trees still get wrong.
/// The quantile loss has no useful second derivative: the splits use h = 1 and each leaf is the quantile of its residuals (Friedman's TreeBoost).
/// Single-threaded and deterministic. Meant for tables that fit in memory; it is not a replacement for LightGBM or XGBoost on large data.
/// </summary>
public static class GradientBoosting
{
    /// <summary>Fits a model. Rows of <paramref name="x"/> are observations, columns are features; NaN is a missing value, whose side is learned at each split.</summary>
    public static BoostedTrees<T> Fit<T>(NDArray<T> x, ReadOnlySpan<T> y, BoostingOptions<T>? options = null) where T : IFloatingPointIeee754<T>
    {
        options ??= new();
        if (options.EarlyStoppingRounds > 0) throw new ArgumentException("Early stopping needs a validation set.", nameof(options));
        return FitCore(x, y, null, default, options);
    }

    /// <summary>Fits a model and follows its loss on a validation set. For time series the validation rows must come after the training rows.</summary>
    public static BoostedTrees<T> Fit<T>(NDArray<T> x, ReadOnlySpan<T> y, NDArray<T> validationX, ReadOnlySpan<T> validationY, BoostingOptions<T>? options = null) where T : IFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(validationX);
        return FitCore(x, y, validationX, validationY, options ?? new());
    }

    static BoostedTrees<T> FitCore<T>(NDArray<T> x, ReadOnlySpan<T> ySpan, NDArray<T>? vx, ReadOnlySpan<T> vy, BoostingOptions<T> options) where T : IFloatingPointIeee754<T>
    {
        options.Validate();
        x = Table.Rows(x);
        if (vx is not null) vx = Table.Rows(vx);
        CheckData(x, ySpan, options.Loss);
        if (vx is not null)
        {
            CheckData(vx, vy, options.Loss);
            if (vx.Shape[1] != x.Shape[1]) throw new ArgumentException("Training and validation must have the same features.", nameof(vx));
        }
        T[] y = ySpan.ToArray();
        int n = y.Length, features = x.Shape[1];
        var table = new Table<T>(x);
        T initial = T.IsNaN(options.InitialScore) ? BestConstant(y, options) : options.InitialScore;
        T[] f = new T[n], g = new T[n], h = new T[n], vf = new T[vy.Length];
        Array.Fill(f, initial);
        Array.Fill(vf, initial);
        T level = options.QuantileLevel;
        Func<ReadOnlyMemory<int>, T>? leaf = options.Loss != BoostingLoss.Quantile ? null : rows =>
        {
            var residuals = new T[rows.Length];
            for (int i = 0; i < residuals.Length; i++) { int r = rows.Span[i]; residuals[i] = y[r] - f[r]; }
            return Quantile(residuals, options.QuantileLevel);
        };

        var trees = new List<RegressionTree<T>>();
        var trainingLoss = new List<T> { MeanLoss<T>(y, f, options.Loss, level) };
        var validationLoss = new List<T>();
        if (vx is not null) validationLoss.Add(MeanLoss(vy, vf, options.Loss, level));
        int best = 0;
        var random = new Random(options.Seed);
        for (int round = 1; round <= options.Rounds; round++)
        {
            Derivatives(y, f, options.Loss, level, g, h);
            int[]? rowSample = Draw(random, n, options.RowFraction), featureSample = Draw(random, features, options.FeatureFraction);
            var tree = new TreeBuilder<T>(table, options.Tree, g, h, rowSample, featureSample, leaf).Build();
            trees.Add(tree);
            for (int i = 0; i < n; i++) f[i] += options.LearningRate * tree.Predict(Table.Row(x, i));
            trainingLoss.Add(MeanLoss<T>(y, f, options.Loss, level));
            if (vx is null) continue;
            for (int i = 0; i < vf.Length; i++) vf[i] += options.LearningRate * tree.Predict(Table.Row(vx, i));
            validationLoss.Add(MeanLoss(vy, vf, options.Loss, level));
            if (options.EarlyStoppingRounds == 0) continue;
            if (validationLoss[round] < validationLoss[best]) best = round;
            else if (round - best >= options.EarlyStoppingRounds) break;
        }
        if (options.EarlyStoppingRounds > 0) trees.RemoveRange(best, trees.Count - best);
        return new(trees.ToArray(), features, options.Loss, initial, options.LearningRate, trainingLoss.ToArray(), validationLoss.ToArray());
    }

    static void CheckData<T>(NDArray<T> x, ReadOnlySpan<T> y, BoostingLoss loss) where T : IFloatingPointIeee754<T>
    {
        Table.Check(x, y);
        if (loss != BoostingLoss.Logistic) return;
        foreach (T v in y) if (v != T.Zero && v != T.One) throw new ArgumentException("The logistic loss needs targets 0 or 1.", nameof(y));
    }

    static T BestConstant<T>(T[] y, BoostingOptions<T> options) where T : IFloatingPointIeee754<T>
    {
        if (options.Loss == BoostingLoss.Quantile) return Quantile(y, options.QuantileLevel);
        T sum = T.Zero;
        foreach (T v in y) sum += v;
        T mean = sum / T.CreateChecked(y.Length);
        if (options.Loss == BoostingLoss.SquaredError) return mean;
        if (mean == T.Zero || mean == T.One) throw new ArgumentException("The logistic loss needs both classes to estimate the initial log-odds; otherwise set InitialScore.", nameof(y));
        return T.Log(mean / (T.One - mean));
    }

    static void Derivatives<T>(T[] y, T[] f, BoostingLoss loss, T level, T[] g, T[] h) where T : IFloatingPointIeee754<T>
    {
        for (int i = 0; i < y.Length; i++)
            switch (loss)
            {
                case BoostingLoss.SquaredError: g[i] = f[i] - y[i]; h[i] = T.One; break;
                case BoostingLoss.Logistic: T p = Sigmoid(f[i]); g[i] = p - y[i]; h[i] = p * (T.One - p); break;
                default: g[i] = y[i] > f[i] ? -level : T.One - level; h[i] = T.One; break;
            }
    }

    static T MeanLoss<T>(ReadOnlySpan<T> y, T[] f, BoostingLoss loss, T level) where T : IFloatingPointIeee754<T>
    {
        T sum = T.Zero, two = T.One + T.One;
        for (int i = 0; i < y.Length; i++)
        {
            T e = y[i] - f[i];
            sum += loss switch
            {
                BoostingLoss.SquaredError => e * e / two,
                // log(1 + e^f) − y·f, written so that e^f cannot overflow
                BoostingLoss.Logistic => T.Max(f[i], T.Zero) - y[i] * f[i] + T.Log(T.One + T.Exp(-T.Abs(f[i]))),
                _ => T.Max(level * e, (level - T.One) * e),
            };
        }
        return sum / T.CreateChecked(y.Length);
    }

    /// <summary>1/(1 + e^(−s)), without overflow on either side.</summary>
    internal static T Sigmoid<T>(T s) where T : IFloatingPointIeee754<T>
    {
        if (s >= T.Zero) return T.One / (T.One + T.Exp(-s));
        T e = T.Exp(s);
        return e / (T.One + e);
    }

    /// <summary>The order statistic ⌈n·p⌉ (inverse of the empirical distribution): unlike an interpolated quantile, it always minimises the pinball loss of a constant.</summary>
    static T Quantile<T>(T[] values, T level) where T : IFloatingPointIeee754<T>
    {
        var result = new T[1];
        Statistics.Quantile<T, T>(values, new Lane(values.Length, 1, 1), [level], result, QuantileMethod.InvertedCdf);
        return result[0];
    }

    /// <summary>A sorted sample without replacement of at least one element, or null for "all".</summary>
    static int[]? Draw<T>(Random random, int n, T fraction) where T : IFloatingPointIeee754<T>
    {
        if (fraction >= T.One) return null;
        int count = int.Clamp(int.CreateSaturating(T.Round(T.CreateChecked(n) * fraction)), 1, n);
        var all = Enumerable.Range(0, n).ToArray();
        for (int i = 0; i < count; i++) { int j = random.Next(i, n); (all[i], all[j]) = (all[j], all[i]); }
        var sample = all[..count];
        Array.Sort(sample);
        return sample;
    }
}
