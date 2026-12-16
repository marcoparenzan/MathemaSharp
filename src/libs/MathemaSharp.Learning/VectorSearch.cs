// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using MathemaSharp.LinearAlgebra;

namespace MathemaSharp.Learning;

/// <summary>How far apart two vectors are; smaller means more similar.</summary>
public enum VectorDistance
{
    /// <summary>Squared Euclidean distance.</summary>
    Euclidean,
    /// <summary>1 − cosine of the angle; zero vectors are rejected.</summary>
    Cosine,
    /// <summary>Minus the dot product (not a metric: the approximate index has no guarantee of quality with it).</summary>
    InnerProduct,
}

/// <summary>A collection of vectors of one length that can be asked for the nearest ones. Ids are the order of insertion, from 0.</summary>
public abstract class VectorIndex<T> where T : IFloatingPointIeee754<T>
{
    private protected readonly List<T[]> Vectors = [];

    private protected VectorIndex(int dimension, VectorDistance distance)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(dimension, 1);
        if (!Enum.IsDefined(distance)) throw new ArgumentOutOfRangeException(nameof(distance));
        Dimension = dimension;
        Metric = distance;
    }

    public int Dimension { get; }
    public VectorDistance Metric { get; }
    public int Count => Vectors.Count;

    private protected T[] Prepare(ReadOnlySpan<T> vector)
    {
        if (vector.Length != Dimension) throw new ArgumentException($"{Dimension} values are expected.", nameof(vector));
        var v = vector.ToArray();
        foreach (T x in v) if (!T.IsFinite(x)) throw new ArgumentException("The values must be finite.", nameof(vector));
        if (Metric != VectorDistance.Cosine) return v;
        T norm = MatrixAlgebra.NormL2<T>(v);
        if (norm == T.Zero) throw new ArgumentException("A zero vector has no direction.", nameof(vector));
        for (int i = 0; i < v.Length; i++) v[i] /= norm;
        return v;
    }

    private protected T Distance(T[] a, T[] b)
    {
        T s = T.Zero;
        if (Metric == VectorDistance.Euclidean)
        {
            for (int i = 0; i < a.Length; i++) { T d = a[i] - b[i]; s += d * d; }
            return s;
        }
        for (int i = 0; i < a.Length; i++) s += a[i] * b[i];
        return Metric == VectorDistance.Cosine ? T.One - s : -s;
    }

    /// <summary>The vectors of a saved index, as they were stored: preparing them again could change their last bit.</summary>
    private protected void Restore(System.Text.Json.JsonElement saved)
    {
        foreach (var item in saved.GetProperty("vectors").EnumerateArray())
        {
            var v = Serialization.ModelJson.Numbers<T>(item, "values");
            Serialization.ModelJson.Require(v.Length == Dimension && v.All(T.IsFinite), "A stored vector is not valid.");
            Vectors.Add(v);
        }
    }

    /// <summary>Stores a copy of the vector and returns its id.</summary>
    public abstract int Add(ReadOnlySpan<T> vector);

    /// <summary>The <paramref name="count"/> nearest vectors, nearest first (ties: the lowest id).</summary>
    public abstract (int Id, T Distance)[] Search(ReadOnlySpan<T> query, int count);
}

/// <summary>Compares the query with every vector: exact, and the yardstick for approximate indexes.</summary>
public sealed partial class ExactIndex<T>(int dimension, VectorDistance distance = VectorDistance.Euclidean) : VectorIndex<T>(dimension, distance)
    where T : IFloatingPointIeee754<T>
{
    public override int Add(ReadOnlySpan<T> vector) { Vectors.Add(Prepare(vector)); return Count - 1; }

    public override (int Id, T Distance)[] Search(ReadOnlySpan<T> query, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var q = Prepare(query);
        return Vectors.Select((v, i) => (Id: i, Distance: Distance(q, v))).OrderBy(p => p.Distance).ThenBy(p => p.Id).Take(count).ToArray();
    }
}

/// <summary>
/// Hierarchical navigable small world graph (Malkov and Yashunin, 2018): each vector is linked to some near ones, on several levels of
/// decreasing density. A search walks greedily down from the top and explores the bottom level with a list of <c>efSearch</c> candidates,
/// so it looks at a small part of the collection and may miss some of the true neighbours.
/// </summary>
public sealed partial class HnswIndex<T> : VectorIndex<T> where T : IFloatingPointIeee754<T>
{
    readonly List<List<int>[]> links = [];   // links[id][level]
    readonly int m, efConstruction, seed;
    readonly Random random;
    int entry = -1;

    public HnswIndex(int dimension, VectorDistance distance = VectorDistance.Euclidean, int m = 16, int efConstruction = 200, int seed = 0)
        : base(dimension, distance)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(m, 2);
        ArgumentOutOfRangeException.ThrowIfLessThan(efConstruction, 1);
        this.m = m;
        this.efConstruction = efConstruction;
        this.seed = seed;
        random = new Random(seed);
    }

    /// <summary>Candidates kept while searching: more means better recall and more work. At least the number of results asked for is used.</summary>
    public int EfSearch { get; set; } = 64;

    int Top => links[entry].Length - 1;

    public override int Add(ReadOnlySpan<T> vector)
    {
        var v = Prepare(vector);
        int id = Count, level = (int)(-Math.Log(1 - random.NextDouble()) / Math.Log(m));
        Vectors.Add(v);
        links.Add(Enumerable.Range(0, level + 1).Select(_ => new List<int>()).ToArray());
        if (entry < 0) { entry = id; return id; }

        var nearest = (Distance: Distance(v, Vectors[entry]), Id: entry);
        for (int l = Top; l > level; l--) nearest = Descend(v, nearest, l);
        var starts = new List<(T Distance, int Id)> { nearest };
        for (int l = Math.Min(level, Top); l >= 0; l--)
        {
            starts = SearchLevel(v, starts, efConstruction, l);
            foreach (int other in Select(starts, m))
            {
                links[id][l].Add(other);
                var back = links[other][l];
                back.Add(id);
                int limit = l == 0 ? 2 * m : m;
                if (back.Count <= limit) continue;
                var candidates = back.Select(n => (Distance: Distance(Vectors[other], Vectors[n]), Id: n)).Order().ToList();
                var kept = Select(candidates, limit);
                back.Clear();
                back.AddRange(kept);
            }
        }
        if (level > Top) entry = id;
        return id;
    }

    public override (int Id, T Distance)[] Search(ReadOnlySpan<T> query, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var q = Prepare(query);
        if (entry < 0 || count == 0) return [];
        var nearest = (Distance: Distance(q, Vectors[entry]), Id: entry);
        for (int l = Top; l > 0; l--) nearest = Descend(q, nearest, l);
        return SearchLevel(q, [nearest], Math.Max(EfSearch, count), 0).Take(count).Select(p => (p.Id, p.Distance)).ToArray();
    }

    (T Distance, int Id) Descend(T[] q, (T Distance, int Id) current, int level)
    {
        for (bool moved = true; moved;)
        {
            moved = false;
            foreach (int n in links[current.Id][level])
            {
                T d = Distance(q, Vectors[n]);
                if (d < current.Distance) { current = (d, n); moved = true; }
            }
        }
        return current;
    }

    /// <summary>Best-first search of one level (algorithm 2): returns up to <paramref name="ef"/> vectors, nearest first.</summary>
    List<(T Distance, int Id)> SearchLevel(T[] q, List<(T Distance, int Id)> starts, int ef, int level)
    {
        var seen = new HashSet<int>();
        var open = new PriorityQueue<(T Distance, int Id), (T, int)>();
        var found = new PriorityQueue<(T Distance, int Id), (T, int)>(Comparer<(T, int)>.Create((a, b) => b.CompareTo(a)));   // farthest first
        foreach (var s in starts)
        {
            if (!seen.Add(s.Id)) continue;
            open.Enqueue(s, s);
            found.Enqueue(s, s);
            if (found.Count > ef) found.Dequeue();
        }
        while (open.TryDequeue(out var current, out _))
        {
            if (found.Count >= ef && current.Distance > found.Peek().Distance) break;
            foreach (int n in links[current.Id][level])
            {
                if (!seen.Add(n)) continue;
                var candidate = (Distance: Distance(q, Vectors[n]), Id: n);
                if (found.Count >= ef && candidate.Distance >= found.Peek().Distance) continue;
                open.Enqueue(candidate, candidate);
                found.Enqueue(candidate, candidate);
                if (found.Count > ef) found.Dequeue();
            }
        }
        var result = found.UnorderedItems.Select(p => p.Element).ToList();
        result.Sort();
        return result;
    }

    /// <summary>The neighbour choice of algorithm 4: a candidate is linked when it is not nearer to a neighbour already chosen than to the
    /// point, which keeps links in different directions; the places left over go to the nearest of the rejected ones. A copy of a chosen
    /// vector is rejected: otherwise many identical vectors would take all the links and cut the others off the graph.</summary>
    List<int> Select(List<(T Distance, int Id)> candidates, int count)
    {
        var chosen = new List<int>();
        var rejected = new List<int>();
        foreach (var (distance, id) in candidates)
        {
            if (chosen.Count >= count) break;
            if (chosen.All(c => Distance(Vectors[id], Vectors[c]) >= distance && !Vectors[id].AsSpan().SequenceEqual(Vectors[c]))) chosen.Add(id); else rejected.Add(id);
        }
        chosen.AddRange(rejected.Take(count - chosen.Count));
        return chosen;
    }
}
