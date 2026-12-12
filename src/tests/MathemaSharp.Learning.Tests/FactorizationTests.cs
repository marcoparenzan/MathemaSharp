// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using MathemaSharp.LinearAlgebra;
using Xunit;

namespace MathemaSharp.Learning.Tests;

public class FactorizationTests
{
    /// <summary>A table with two hidden tastes, biases and noise; a fraction of the cells is known, the others are returned apart.</summary>
    static (List<Rating<double>> Known, List<Rating<double>> Hidden) Sample(int users, int items, double known, double noise, int seed)
    {
        var r = new Random(seed);
        double N() => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());
        double[][] Vectors(int n) => Enumerable.Range(0, n).Select(_ => new[] { N(), N(), 0.4 * N() }).ToArray();
        double[][] p = Vectors(users), q = Vectors(items);
        List<Rating<double>> a = [], b = [];
        for (int u = 0; u < users; u++)
            for (int i = 0; i < items; i++)
            {
                double value = 3 + p[u][2] + q[i][2] + p[u][0] * q[i][0] + p[u][1] * q[i][1] + noise * N();
                (r.NextDouble() < known ? a : b).Add(new(u, i, value));
            }
        return (a, b);
    }

    static double Rmse(FactorModel<double> m, List<Rating<double>> cells) => Math.Sqrt(cells.Average(c => Math.Pow(c.Value - m.Predict(c.User, c.Item), 2)));

    /// <summary>On a complete table without biases the minimum is known exactly: the SVD with every singular value σ replaced by max(σ − λ, 0).</summary>
    [Fact]
    public void CompleteTableGivesTheSoftThresholdedSvd()
    {
        const int users = 9, items = 5;
        const double lambda = 1.5;
        var r = new Random(3);
        var table = Enumerable.Range(0, users * items).Select(_ => 4 * r.NextDouble() - 1).ToArray();
        var ratings = table.Select((v, n) => new Rating<double>(n / items, n % items, v)).ToList();
        var model = MatrixFactorization.FitAls(ratings, users, items, new() { Factors = items, L2 = lambda, Biases = false, Iterations = 3000 });
        var (u, s, v) = DenseLinearAlgebra.ThinSvd(table, users, items);
        Assert.Contains(s, x => x < lambda);      // some directions must vanish
        Assert.Contains(s, x => x > lambda);
        double minimum = 0;
        for (int a = 0; a < users; a++)
            for (int b = 0; b < items; b++)
            {
                double expected = 0;
                for (int k = 0; k < items; k++) expected += u[a * items + k] * Math.Max(s[k] - lambda, 0) * v[b * items + k];
                Assert.Equal(expected, model.Predict(a, b), 8);
                minimum += Math.Pow(table[a * items + b] - expected, 2);
            }
        minimum += 2 * lambda * s.Sum(x => Math.Max(x - lambda, 0));   // |P|² + |Q|² at the minimum is twice the nuclear norm
        Assert.Equal(minimum, model.Objective[^1], 8);
    }

    [Fact]
    public void AlsNeverIncreasesTheObjectiveAndStopsWhereTheGradientVanishes()
    {
        const double lambda = 2;
        var (known, _) = Sample(25, 18, 0.5, 0.2, 1);
        var m = MatrixFactorization.FitAls(known, 25, 18, new() { Factors = 3, L2 = lambda, Iterations = 4000 });
        for (int t = 1; t < m.Objective.Count; t++) Assert.True(m.Objective[t] <= m.Objective[t - 1] * (1 + 1e-13), $"pass {t}");
        // half the derivative of the objective with respect to every parameter, written independently of the solver
        for (int u = 0; u < 25; u++)
        {
            var own = known.Where(c => c.User == u).ToArray();
            double E(Rating<double> c) => c.Value - m.Predict(c.User, c.Item);
            Assert.True(Math.Abs(lambda * m.UserBias(u) - own.Sum(E)) < 1e-6);
            for (int k = 0; k < 3; k++) Assert.True(Math.Abs(lambda * m.UserFactors(u)[k] - own.Sum(c => E(c) * m.ItemFactors(c.Item)[k])) < 1e-6);
        }
    }

    [Fact]
    public void HiddenCellsArePredictedBetterThanWithBiasesOnly()
    {
        var (known, hidden) = Sample(80, 60, 0.4, 0.1, 5);
        var baseline = MatrixFactorization.FitAls(known, 80, 60, new() { Factors = 0, L2 = 0.5 });
        var model = MatrixFactorization.FitAls(known, 80, 60, new() { Factors = 2, L2 = 0.5, Iterations = 50 });
        Assert.True(Rmse(baseline, hidden) > 1);
        Assert.True(Rmse(model, hidden) < 0.2, $"{Rmse(model, hidden)}");    // the noise alone is 0.1
    }

    [Fact]
    public void SgdReachesTheObjectiveOfAls()
    {
        var (known, hidden) = Sample(60, 40, 0.5, 0.2, 8);
        var als = MatrixFactorization.FitAls(known, 60, 40, new() { Factors = 2, L2 = 1, Iterations = 200 });
        var sgd = MatrixFactorization.FitSgd(known, 60, 40, new() { Factors = 2, L2 = 1, Iterations = 400, LearningRate = 0.03, Decay = 0.05 });
        Assert.InRange(sgd.Objective[^1] / als.Objective[^1], 1 - 1e-9, 1.01);
        Assert.Equal(Rmse(als, hidden), Rmse(sgd, hidden), 1);
        Assert.Throws<ArithmeticException>(() => MatrixFactorization.FitSgd(known, 60, 40, new() { LearningRate = 5 }));
    }

    [Fact]
    public void UsersAndItemsWithoutRatingsFallBack()
    {
        var (known, _) = Sample(10, 8, 0.7, 0.1, 2);
        var m = MatrixFactorization.FitAls(known, 11, 9, new() { Factors = 2 });
        Assert.Equal(m.Mean, m.Predict(10, 8));
        Assert.Equal(m.Mean + m.ItemBias(3), m.Predict(10, 3));
        Assert.Equal(known.Average(c => c.Value), m.Mean, 12);
        Assert.Empty(m.SimilarItems(8, 3));
        Assert.DoesNotContain(m.SimilarItems(0, 20), p => p.Item == 8);
    }

    [Fact]
    public void RecommendationsExcludeWhatTheUserRated()
    {
        // two groups with opposite tastes; user 0 belongs to the first one and has not rated items 2 and 5
        List<Rating<double>> known = [];
        for (int u = 0; u < 8; u++)
            for (int i = 0; i < 6; i++)
                if (u != 0 || (i != 2 && i != 5)) known.Add(new(u, i, u % 2 == 0 == i < 3 ? 5 : 1));
        var m = MatrixFactorization.FitAls(known, 8, 6, new() { Factors = 1, L2 = 0.1 });
        var top = m.Recommend(0, 10);
        Assert.Equal([2, 5], top.Select(p => p.Item));
        Assert.InRange(top[0].Score, 4.5, 5.5);
        Assert.InRange(top[1].Score, 0.5, 1.5);
        Assert.Equal([1, 2], m.SimilarItems(0, 2).Select(p => p.Item).Order());
        Assert.True(m.SimilarItems(0, 5)[^1].Cosine < -0.99);
        Assert.Single(m.Recommend(0, 1));
    }

    [Fact]
    public void SameSeedSameModel()
    {
        var (known, _) = Sample(12, 10, 0.6, 0.1, 4);
        double One(int seed) => MatrixFactorization.FitSgd(known, 12, 10, new() { Factors = 3, Seed = seed, Iterations = 3 }).Predict(1, 1);
        Assert.Equal(One(1), One(1));
        Assert.NotEqual(One(1), One(2));
    }

    [Fact]
    public void EveryFormatAgreesWithDouble()
    {
        var (known, _) = Sample(12, 10, 0.6, 0.1, 6);
        known = known.Select(c => c with { Value = Math.Round(c.Value * 64) / 64 }).ToList();
        double[] expected = Run<double>();
        Compare<float>(1e-3); Compare<Half>(0.5); Compare<Decimal32>(1e-2); Compare<Decimal64>(1e-9); Compare<Decimal128>(1e-9);

        void Compare<T>(double tolerance) where T : IFloatingPointIeee754<T>
        {
            double worst = Run<T>().Zip(expected, (a, b) => Math.Abs(a - b)).Max();
            Assert.True(worst <= tolerance, $"{typeof(T).Name}: {worst}");
        }

        double[] Run<T>() where T : IFloatingPointIeee754<T>
        {
            var m = MatrixFactorization.FitAls(known.Select(c => new Rating<T>(c.User, c.Item, T.CreateChecked(c.Value))).ToList(), 12, 10, new() { Factors = 2, Iterations = 10 });
            return Enumerable.Range(0, 120).Select(n => double.CreateChecked(m.Predict(n / 10, n % 10))).ToArray();
        }
    }

    [Fact]
    public void InvalidInputsAreRejected()
    {
        List<Rating<double>> one = [new(0, 0, 1)];
        Assert.Throws<ArgumentException>(() => MatrixFactorization.FitAls<double>([], 1, 1));
        Assert.Throws<ArgumentException>(() => MatrixFactorization.FitAls<double>([new(1, 0, 1)], 1, 1));
        Assert.Throws<ArgumentException>(() => MatrixFactorization.FitAls<double>([new(0, 0, double.NaN)], 1, 1));
        Assert.Throws<ArgumentException>(() => MatrixFactorization.FitAls<double>([new(0, 0, 1), new(0, 0, 2)], 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MatrixFactorization.FitAls(one, 1, 1, new() { L2 = 0 }));
        Assert.Throws<ArgumentException>(() => MatrixFactorization.FitAls(one, 1, 1, new() { Factors = 0, Biases = false }));
        Assert.Throws<ArgumentOutOfRangeException>(() => MatrixFactorization.FitAls(one, 0, 1));
    }
}
