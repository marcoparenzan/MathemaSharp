// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using MathemaSharp.LinearAlgebra;

namespace MathemaSharp.Learning;

/// <summary>One known cell of the users × items table. Indices start at 0.</summary>
public readonly record struct Rating<T>(int User, int Item, T Value);

/// <summary>Options of <see cref="MatrixFactorization"/>.</summary>
public sealed record FactorizationOptions<T> where T : IFloatingPointIeee754<T>
{
    /// <summary>Length k of the vector of each user and item. 0 keeps only the mean and the biases: the baseline that the factors must beat.</summary>
    public int Factors { get; init; } = 8;

    /// <summary>λ &gt; 0: penalty on the squares of all the parameters except the mean.</summary>
    public T L2 { get; init; } = T.One;

    /// <summary>True: r ≈ μ + bᵤ + cᵢ + pᵤ·qᵢ. False: r ≈ pᵤ·qᵢ.</summary>
    public bool Biases { get; init; } = true;

    /// <summary>Passes over the data: for ALS one pass solves all the users and then all the items.</summary>
    public int Iterations { get; init; } = 20;

    /// <summary>Seed of the starting factors and, for SGD, of the order of the ratings.</summary>
    public int Seed { get; init; }

    /// <summary>SGD only: the step of the first pass.</summary>
    public T LearningRate { get; init; } = T.One / T.CreateChecked(50);

    /// <summary>SGD only: the step of pass t (from 0) is LearningRate / (1 + Decay·t).</summary>
    public T Decay { get; init; } = T.Zero;

    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegative(Factors);
        if (Factors == 0 && !Biases) throw new ArgumentException("Without factors and biases there is nothing to fit.", nameof(Factors));
        if (!T.IsFinite(L2) || L2 <= T.Zero) throw new ArgumentOutOfRangeException(nameof(L2));
        ArgumentOutOfRangeException.ThrowIfLessThan(Iterations, 1);
        if (!T.IsFinite(LearningRate) || LearningRate <= T.Zero) throw new ArgumentOutOfRangeException(nameof(LearningRate));
        if (!T.IsFinite(Decay) || Decay < T.Zero) throw new ArgumentOutOfRangeException(nameof(Decay));
    }
}

/// <summary>A fitted factorisation. A user or item without ratings has zero factors and bias, so its prediction falls back on the mean and on the other bias.</summary>
public sealed partial class FactorModel<T> where T : IFloatingPointIeee754<T>
{
    readonly T[][] users, items;   // each vector: the k factors, then the bias when the model has one
    readonly int[][] rated;
    readonly bool biases;

    internal FactorModel(T[][] users, T[][] items, int[][] rated, T mean, int factors, bool biases, T[] objective)
    {
        this.users = users; this.items = items; this.rated = rated; this.biases = biases;
        Mean = mean; Factors = factors; Objective = objective;
    }

    public int UserCount => users.Length;
    public int ItemCount => items.Length;
    public int Factors { get; }

    /// <summary>μ, the mean of the ratings; 0 without biases.</summary>
    public T Mean { get; }

    /// <summary>Σ(r − r̂)² + λ·(sum of the squares of the parameters), before the first pass (element 0) and after each one.</summary>
    public IReadOnlyList<T> Objective { get; }

    public ReadOnlySpan<T> UserFactors(int user) => users[user].AsSpan(0, Factors);
    public ReadOnlySpan<T> ItemFactors(int item) => items[item].AsSpan(0, Factors);
    public T UserBias(int user) => biases ? users[user][Factors] : T.Zero;
    public T ItemBias(int item) => biases ? items[item][Factors] : T.Zero;

    /// <summary>The estimated rating. It is not limited to the scale of the ratings.</summary>
    public T Predict(int user, int item) => MatrixFactorization.Estimate(Mean, users[user], items[item], Factors, biases);

    /// <summary>The items with the highest estimate among those the user has not rated (ties: the lowest index).</summary>
    public (int Item, T Score)[] Recommend(int user, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var known = rated[user].ToHashSet();
        return Enumerable.Range(0, ItemCount).Where(i => !known.Contains(i)).Select(i => (Item: i, Score: Predict(user, i)))
            .OrderByDescending(p => p.Score).ThenBy(p => p.Item).Take(count).ToArray();
    }

    /// <summary>The items whose factors point in the most similar direction (cosine in [−1, 1]): "people who liked this also liked that". Items with zero factors are left out.</summary>
    public (int Item, T Cosine)[] SimilarItems(int item, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        T[] a = items[item];
        T norm = Norm(a);
        if (norm == T.Zero) return [];
        return Enumerable.Range(0, ItemCount).Where(i => i != item && Norm(items[i]) > T.Zero)
            .Select(i => (Item: i, Cosine: T.Clamp(MatrixFactorization.Dot(a, items[i], Factors) / norm / Norm(items[i]), -T.One, T.One)))
            .OrderByDescending(p => p.Cosine).ThenBy(p => p.Item).Take(count).ToArray();
    }

    T Norm(T[] v) => MatrixAlgebra.NormL2<T>(v.AsSpan(0, Factors));
}

/// <summary>
/// Collaborative filtering by matrix factorisation (Koren, Bell and Volinsky, 2009): the known cells of a users × items table are explained by short vectors
/// of users and items, and the unknown cells are read from their products. Both methods minimise
/// Σ(r − μ − bᵤ − cᵢ − pᵤ·qᵢ)² + λ(Σ|pᵤ|² + Σ|qᵢ|² + Σbᵤ² + Σcᵢ²) over the known cells only: an unknown cell is not a zero.
/// The vectors are not unique (a rotation gives the same products) and have no meaning on their own.
/// For explicit ratings; clicks and purchases without a score need the weighted variant of Hu, Koren and Volinsky, which is not here.
/// </summary>
public static class MatrixFactorization
{
    /// <summary>Alternating least squares: with the items fixed every user is a ridge regression solved exactly, and vice versa. The objective never increases, except for rounding.
    /// The result is a local minimum that can depend on the seed.</summary>
    public static FactorModel<T> FitAls<T>(IReadOnlyList<Rating<T>> ratings, int users, int items, FactorizationOptions<T>? options = null) where T : IFloatingPointIeee754<T>
    {
        var s = new State<T>(ratings, users, items, options ?? new());
        var objective = new List<T> { s.Objective() };
        for (int t = 0; t < s.Options.Iterations; t++)
        {
            for (int u = 0; u < users; u++) s.Solve(s.Users[u], s.ByUser[u], s.Items, r => r.Item);
            for (int i = 0; i < items; i++) s.Solve(s.Items[i], s.ByItem[i], s.Users, r => r.User);
            objective.Add(s.Objective());
        }
        return s.Model(objective);
    }

    /// <summary>Stochastic gradient descent on the same objective: one small correction per rating, in a random order. Cheaper per pass, but it needs a suitable step;
    /// with a constant step it keeps moving around the minimum. Throws <see cref="ArithmeticException"/> when it diverges.</summary>
    public static FactorModel<T> FitSgd<T>(IReadOnlyList<Rating<T>> ratings, int users, int items, FactorizationOptions<T>? options = null) where T : IFloatingPointIeee754<T>
    {
        var s = new State<T>(ratings, users, items, options ?? new());
        var o = s.Options;
        var objective = new List<T> { s.Objective() };
        var order = Enumerable.Range(0, ratings.Count).ToArray();
        for (int t = 0; t < o.Iterations; t++)
        {
            s.Random.Shuffle(order);
            T step = o.LearningRate / (T.One + o.Decay * T.CreateChecked(t));
            foreach (int n in order)
            {
                var r = s.Ratings[n];
                T[] p = s.Users[r.User], q = s.Items[r.Item];
                T e = r.Value - Estimate(s.Mean, p, q, o.Factors, o.Biases);
                // the penalty of a vector is shared among its ratings, so that one pass applies it once
                T lp = o.L2 / T.CreateChecked(s.ByUser[r.User].Length), lq = o.L2 / T.CreateChecked(s.ByItem[r.Item].Length);
                for (int k = 0; k < o.Factors; k++)
                {
                    T pk = p[k], qk = q[k];
                    p[k] += step * (e * qk - lp * pk);
                    q[k] += step * (e * pk - lq * qk);
                }
                if (!o.Biases) continue;
                p[o.Factors] += step * (e - lp * p[o.Factors]);
                q[o.Factors] += step * (e - lq * q[o.Factors]);
            }
            T value = s.Objective();
            if (!T.IsFinite(value)) throw new ArithmeticException($"SGD diverged at pass {t + 1}: use a smaller LearningRate.");
            objective.Add(value);
        }
        return s.Model(objective);
    }

    internal static T Estimate<T>(T mean, T[] user, T[] item, int factors, bool biases) where T : IFloatingPointIeee754<T>
    {
        T s = mean + Dot(user, item, factors);
        return biases ? s + user[factors] + item[factors] : s;
    }

    internal static T Dot<T>(T[] a, T[] b, int n) where T : IFloatingPointIeee754<T>
    {
        T s = T.Zero;
        for (int k = 0; k < n; k++) s += a[k] * b[k];
        return s;
    }

    sealed class State<T> where T : IFloatingPointIeee754<T>
    {
        public readonly FactorizationOptions<T> Options;
        public readonly Rating<T>[] Ratings;
        public readonly Rating<T>[][] ByUser, ByItem;
        public readonly T[][] Users, Items;
        public readonly T Mean = T.Zero;
        public readonly Random Random;
        readonly int width;
        readonly int[] pivots;
        readonly T[] x;

        public State(IReadOnlyList<Rating<T>> ratings, int users, int items, FactorizationOptions<T> options)
        {
            ArgumentNullException.ThrowIfNull(ratings);
            ArgumentOutOfRangeException.ThrowIfLessThan(users, 1);
            ArgumentOutOfRangeException.ThrowIfLessThan(items, 1);
            options.Validate();
            if (ratings.Count == 0) throw new ArgumentException("At least one rating is required.", nameof(ratings));
            Options = options;
            Ratings = ratings.ToArray();
            var seen = new HashSet<(int, int)>();
            foreach (var r in Ratings)
            {
                if ((uint)r.User >= (uint)users || (uint)r.Item >= (uint)items) throw new ArgumentException($"Rating out of the table: user {r.User}, item {r.Item}.", nameof(ratings));
                if (!T.IsFinite(r.Value)) throw new ArgumentException("The ratings must be finite.", nameof(ratings));
                if (!seen.Add((r.User, r.Item))) throw new ArgumentException($"Two ratings for user {r.User}, item {r.Item}.", nameof(ratings));
                Mean += r.Value;
            }
            Mean = options.Biases ? Mean / T.CreateChecked(Ratings.Length) : T.Zero;
            ByUser = Group(users, r => r.User);
            ByItem = Group(items, r => r.Item);
            Random = new Random(options.Seed);
            width = options.Factors + (options.Biases ? 1 : 0);
            pivots = new int[width];
            x = new T[width];
            Users = Start(ByUser);
            Items = Start(ByItem);
        }

        Rating<T>[][] Group(int count, Func<Rating<T>, int> key)
        {
            var lists = Enumerable.Range(0, count).Select(_ => new List<Rating<T>>()).ToArray();
            foreach (var r in Ratings) lists[key(r)].Add(r);
            return lists.Select(l => l.ToArray()).ToArray();
        }

        /// <summary>Small random factors (all zeros would be a stationary point) and zero biases; zeros for a vector without ratings.</summary>
        T[][] Start(Rating<T>[][] groups) => groups.Select(g =>
        {
            var v = new T[width];
            Array.Fill(v, T.Zero);
            if (g.Length > 0) for (int k = 0; k < Options.Factors; k++) v[k] = T.CreateChecked((Random.NextDouble() - 0.5) / Math.Sqrt(Options.Factors));
            return v;
        }).ToArray();

        /// <summary>The ridge regression of one vector, the other side being fixed: (XᵀX + λI)·v = Xᵀy, where a row of X is the other vector with its bias replaced by 1.</summary>
        public void Solve(T[] v, Rating<T>[] own, T[][] others, Func<Rating<T>, int> other)
        {
            if (own.Length == 0) return;
            var a = new T[width * width];
            Array.Fill(a, T.Zero);
            Array.Fill(v, T.Zero);
            foreach (var r in own)
            {
                T[] o = others[other(r)];
                Array.Copy(o, x, width);
                T y = r.Value - Mean;
                if (Options.Biases) { y -= o[Options.Factors]; x[Options.Factors] = T.One; }
                for (int i = 0; i < width; i++)
                {
                    v[i] += x[i] * y;
                    for (int j = 0; j < width; j++) a[i * width + j] += x[i] * x[j];
                }
            }
            for (int i = 0; i < width; i++) a[i * width + i] += Options.L2;
            if (DenseLinearAlgebra.Lu(a, width, pivots)) throw new ArithmeticException("Singular normal equations: L2 is too small for this number format.");
            DenseLinearAlgebra.LuSolve(a, width, pivots, v, 1);
        }

        public T Objective()
        {
            T errors = T.Zero, squares = T.Zero;
            foreach (var r in Ratings)
            {
                T e = r.Value - Estimate(Mean, Users[r.User], Items[r.Item], Options.Factors, Options.Biases);
                errors += e * e;
            }
            foreach (var v in Users) squares += Dot(v, v, width);
            foreach (var v in Items) squares += Dot(v, v, width);
            return errors + Options.L2 * squares;
        }

        public FactorModel<T> Model(List<T> objective) =>
            new(Users, Items, ByUser.Select(g => g.Select(r => r.Item).ToArray()).ToArray(), Mean, Options.Factors, Options.Biases, objective.ToArray());
    }
}
