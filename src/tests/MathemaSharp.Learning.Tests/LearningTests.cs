// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using Xunit;

namespace MathemaSharp.Learning.Tests;

public class LearningTests
{
    static double[,] Column(params double[] v) { var x = new double[v.Length, 1]; for (int i = 0; i < v.Length; i++) x[i, 0] = v[i]; return x; }

    static (double[,] X, double[] Y) Sample(int n, int seed)
    {
        var r = new Random(seed);
        var x = new double[n, 3];
        var y = new double[n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < 3; j++) x[i, j] = r.NextDouble() * 4 - 2;
            y[i] = Math.Sin(2 * x[i, 0]) + x[i, 1] * x[i, 1] + 0.2 * (r.NextDouble() - 0.5);
        }
        return (x, y);
    }

    [Fact]
    public void StepFunctionGivesOneExactSplit()
    {
        var tree = RegressionTree.Fit(Column(1, 2, 3, 4), [5.0, 5, 9, 9], new() { MaxDepth = 5 });
        Assert.Equal(3, tree.Nodes.Length);
        Assert.Equal(2.5, tree.Nodes[0].Threshold);
        Assert.Equal(16.0, tree.Nodes[0].Gain, 12);      // squared error: 4 · 2² before, 0 after
        Assert.Equal([5.0, 5, 9, 9], tree.Predict(Column(-100, 2.5, 2.6, 1e9)));   // ≤ goes left; no extrapolation
    }

    [Fact]
    public void BestRootSplitAgreesWithExhaustiveSearch()
    {
        var (x, y) = Sample(60, 7);
        var root = RegressionTree.Fit(x, y, new() { MaxDepth = 1 }).Nodes[0];
        double Sse(IEnumerable<int> rows) { var v = rows.Select(i => y[i]).ToArray(); double mean = v.Average(); return v.Sum(e => (e - mean) * (e - mean)); }
        double all = Sse(Enumerable.Range(0, 60)), best = 0;
        int feature = -1;
        for (int f = 0; f < 3; f++)
            for (int k = 0; k < 60; k++)
            {
                var left = Enumerable.Range(0, 60).Where(i => x[i, f] <= x[k, f]).ToArray();
                if (left.Length == 60) continue;
                double gain = all - Sse(left) - Sse(Enumerable.Range(0, 60).Except(left));
                if (gain > best) { best = gain; feature = f; }
            }
        Assert.Equal(feature, root.Feature);
        Assert.Equal(best, root.Gain, 9);
    }

    [Fact]
    public void ConstantTargetOrFeatureDoesNotSplit()
    {
        Assert.Equal(1, RegressionTree.Fit(Column(1, 2, 3, 4, 5, 6, 7), [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1]).LeafCount);
        var tree = RegressionTree.Fit(Column(3, 3, 3), [1.0, 2, 6]);
        Assert.Equal(1, tree.LeafCount);
        Assert.Equal(3.0, tree.Predict([0.0]), 12);
    }

    [Fact]
    public void LimitsAreRespected()
    {
        var (x, y) = Sample(200, 3);
        var tree = RegressionTree.Fit(x, y, new() { MaxDepth = 4, MinSamplesLeaf = 9 });
        Assert.True(tree.LeafCount <= 16);
        int total = 0;
        foreach (var n in tree.Nodes) if (n.IsLeaf) { Assert.True(n.Samples >= 9); total += n.Samples; }
        Assert.Equal(200, total);
        Assert.Equal(y.Average(), RegressionTree.Fit(x, y, new() { MaxDepth = 0 }).Predict([0.0, 0, 0]), 12);
    }

    [Fact]
    public void MissingValuesLearnTheirSide()
    {
        // the missing rows behave like the high ones, then like the low ones
        double[,] x = Column(1, 2, 3, 4, double.NaN, double.NaN);
        var high = RegressionTree.Fit(x, [0.0, 0, 10, 10, 10, 10]);
        Assert.False(high.Nodes[0].MissingLeft);
        Assert.Equal(10.0, high.Predict([double.NaN]));
        var low = RegressionTree.Fit(x, [0.0, 0, 10, 10, 0, 0]);
        Assert.True(low.Nodes[0].MissingLeft);
        Assert.Equal(0.0, low.Predict([double.NaN]));
        // being missing is the only information
        var only = RegressionTree.Fit(Column(1, 1, 1, double.NaN), [2.0, 2, 2, 8], new() { MaxDepth = 1 });
        Assert.Equal([2.0, 8, 2], only.Predict(Column(1, double.NaN, 50)));   // a larger value than any seen is still a value
    }

    [Fact]
    public void AdjacentNumbersAreSeparated()
    {
        double a = 1.0, b = Math.BitIncrement(a), c = Math.BitIncrement(b);
        var tree = RegressionTree.Fit(Column(a, b, c), [1.0, 2, 4], new() { MaxDepth = 3 });
        Assert.Equal([1.0, 2, 4], tree.Predict(Column(a, b, c)));
        double[,] huge = Column(double.MaxValue / 1.5, double.MaxValue);
        Assert.Equal([1.0, 2], RegressionTree.Fit(huge, [1.0, 2]).Predict(huge));
    }

    [Fact]
    public void TrainingLossNeverIncreases()
    {
        var (x, y) = Sample(150, 11);
        var labels = y.Select(v => v > 1 ? 1.0 : 0.0).ToArray();
        foreach (var loss in Enum.GetValues<BoostingLoss>())
        {
            var m = GradientBoosting.Fit(x, loss == BoostingLoss.Logistic ? labels : y, new BoostingOptions<double> { Loss = loss, Rounds = 50, QuantileLevel = 0.8 });
            for (int i = 1; i < m.TrainingLoss.Count; i++) Assert.True(m.TrainingLoss[i] <= m.TrainingLoss[i - 1] + 1e-12, $"{loss} round {i}");
            Assert.True(m.TrainingLoss[^1] < 0.6 * m.TrainingLoss[0], loss.ToString());
        }
    }

    [Fact]
    public void QuantilesCoverTheirLevel()
    {
        var (x, y) = Sample(400, 5);
        foreach (double p in new[] { 0.1, 0.5, 0.9 })
        {
            var f = GradientBoosting.Fit(x, y, new BoostingOptions<double> { Loss = BoostingLoss.Quantile, QuantileLevel = p, Rounds = 60, Tree = new() { MinSamplesLeaf = 20 } }).Predict(x);
            double below = y.Zip(f, (a, b) => a <= b ? 1.0 : 0).Average();
            Assert.InRange(below, p - 0.06, p + 0.06);
        }
    }

    [Fact]
    public void LogisticGivesProbabilitiesAndNeedsTwoClasses()
    {
        var (x, y) = Sample(150, 2);
        var labels = y.Select(v => v > 1 ? 1.0 : 0.0).ToArray();
        var options = new BoostingOptions<double> { Loss = BoostingLoss.Logistic };
        var m = GradientBoosting.Fit(x, labels, options);
        var p = m.Predict(x);
        Assert.All(p, v => Assert.InRange(v, 0, 1));
        Assert.True(p.Zip(labels, (a, b) => (a > 0.5) == (b == 1)).Count(ok => ok) > 140);
        Assert.Equal(p[0], 1 / (1 + Math.Exp(-m.Score(x)[0])), 12);
        Assert.Throws<ArgumentException>(() => GradientBoosting.Fit(x, y, options));
        Assert.Throws<ArgumentException>(() => GradientBoosting.Fit(x, new double[150], options));
    }

    [Fact]
    public void EarlyStoppingKeepsTheBestRound()
    {
        var (x, y) = Sample(80, 21);
        var (vx, vy) = Sample(80, 22);
        var r = new Random(1);
        for (int i = 0; i < y.Length; i++) y[i] += 2 * (r.NextDouble() - 0.5);
        var m = GradientBoosting.Fit(x, y, vx, vy, new BoostingOptions<double> { Rounds = 500, LearningRate = 0.3, EarlyStoppingRounds = 10 });
        int best = m.ValidationLoss.ToList().IndexOf(m.ValidationLoss.Min());
        Assert.Equal(best, m.Trees.Count);
        Assert.Equal(best + 11, m.ValidationLoss.Count);
        double loss = vy.Zip(m.Predict(vx), (a, b) => (a - b) * (a - b) / 2).Average();
        Assert.Equal(m.ValidationLoss[best], loss, 12);
        Assert.Throws<ArgumentException>(() => GradientBoosting.Fit(x, y, new BoostingOptions<double> { EarlyStoppingRounds = 5 }));
    }

    [Fact]
    public void SamplingIsReproducible()
    {
        var (x, y) = Sample(120, 9);
        double[] Run(int seed) => GradientBoosting.Fit(x, y, new BoostingOptions<double> { Rounds = 20, RowFraction = 0.5, FeatureFraction = 0.67, Seed = seed }).Predict(x);
        Assert.Equal(Run(1), Run(1));
        Assert.NotEqual(Run(1), Run(2));
        foreach (var t in GradientBoosting.Fit(x, y, new BoostingOptions<double> { Rounds = 5, RowFraction = 0.5 }).Trees) Assert.Equal(60, t.Nodes[0].Samples);
    }

    [Fact]
    public void ImportanceFindsTheUsefulFeatures()
    {
        var (x, y) = Sample(300, 4);
        var g = GradientBoosting.Fit<double>(x, y).GainImportance();
        Assert.Equal(1.0, g.Sum(), 12);
        Assert.True(g[2] < 0.05 && g[0] > 0.1 && g[1] > 0.1);
    }

    [Fact]
    public void EveryFormatAgreesWithDouble()
    {
        var (x, y) = Sample(80, 13);
        for (int i = 0; i < 80; i++) { y[i] = Math.Round(y[i] * 256) / 256; for (int j = 0; j < 3; j++) x[i, j] = Math.Round(x[i, j] * 256) / 256; }
        var expected = Run<double>();
        Compare<float>(1e-4); Compare<Half>(0.2); Compare<Decimal32>(1e-3); Compare<Decimal64>(1e-11); Compare<Decimal128>(1e-11);

        void Compare<T>(double tolerance) where T : IFloatingPointIeee754<T>
        {
            var actual = Run<T>();
            for (int i = 0; i < actual.Length; i++) Assert.True(Math.Abs(actual[i] - expected[i]) <= tolerance, $"{typeof(T).Name}[{i}]: {actual[i]} vs {expected[i]}");
        }

        double[] Run<T>() where T : IFloatingPointIeee754<T>
        {
            var tx = new T[80, 3];
            for (int i = 0; i < 80; i++) for (int j = 0; j < 3; j++) tx[i, j] = T.CreateChecked(x[i, j]);
            var ty = y.Select(v => T.CreateChecked(v)).ToArray();
            var m = GradientBoosting.Fit<T>(tx, ty, new() { Rounds = 10, Tree = new() { MaxDepth = 2, MinSamplesLeaf = 10, L2 = T.One } });
            return m.Predict(tx).Select(v => double.CreateChecked(v)).ToArray();
        }
    }

    [Fact]
    public void InvalidInputsAreRejected()
    {
        double[,] x = Column(1, 2);
        double[] y = [1, 2];
        Assert.Throws<ArgumentException>(() => RegressionTree.Fit(x, [1.0]));
        Assert.Throws<ArgumentException>(() => RegressionTree.Fit<double>(new double[0, 1], []));
        Assert.Throws<ArgumentException>(() => RegressionTree.Fit(x, [1.0, double.NaN]));
        Assert.Throws<ArgumentException>(() => RegressionTree.Fit<double>(Column(1, double.PositiveInfinity), y));
        Assert.Throws<ArgumentOutOfRangeException>(() => RegressionTree.Fit(x, y, new TreeOptions<double> { L2 = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => GradientBoosting.Fit(x, y, new BoostingOptions<double> { LearningRate = 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => GradientBoosting.Fit(x, y, new BoostingOptions<double> { Loss = BoostingLoss.Quantile, QuantileLevel = 1 }));
        Assert.Throws<ArgumentException>(() => RegressionTree.Fit<double>(x, y).Predict([1.0, 2]));
    }
}
