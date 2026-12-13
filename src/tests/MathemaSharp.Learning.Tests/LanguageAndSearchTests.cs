// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Text.Json;
using Xunit;

namespace MathemaSharp.Learning.Tests;

public class BpeTests
{
    /// <summary>The same merges must give the same token ids as Hugging Face tokenizers (fixture of ops/GenerateBpeOracle.py).</summary>
    [Fact]
    public void EncodingAgreesWithTheReferenceLibrary()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "bpe-oracle.json")));
        var root = document.RootElement;
        var tokenizer = new BpeTokenizer(root.GetProperty("vocabulary").EnumerateArray().Select(v => v.GetString()!),
            root.GetProperty("merges").EnumerateArray().Select(m => (m[0].GetString()!, m[1].GetString()!)));
        foreach (var c in root.GetProperty("cases").EnumerateArray())
        {
            var word = c.GetProperty("word").GetString()!;
            Assert.Equal(c.GetProperty("ids").EnumerateArray().Select(v => v.GetInt32()), tokenizer.Encode(word));
        }
    }

    [Fact]
    public void TrainingMergesTheMostFrequentPairFirst()
    {
        // the classic example of Sennrich et al.: "es" and then "est</w>" come first
        string corpus = string.Join(" ", Enumerable.Repeat("low", 5).Concat(Enumerable.Repeat("lower", 2))
            .Concat(Enumerable.Repeat("newest", 6)).Concat(Enumerable.Repeat("widest", 3)));
        var t = BpeTokenizer.Train(corpus, 100);
        Assert.Equal(("e", "s"), t.Merges[0]);
        Assert.Equal(("es", "t</w>"), t.Merges[1]);
        Assert.Equal(["low", "est</w>"], t.Tokenize("lowest"));
        Assert.Equal("lowest newer", t.Decode(t.Encode("  lowest\n newer ")));
        Assert.Equal(0, t.Encode("Z")[0]);
    }

    [Fact]
    public void VocabularyLimitAndRoundTrip()
    {
        const string corpus = "città città così così più più unbelievable unbelievable 😀😀 😀😀";
        var small = BpeTokenizer.Train(corpus, 30);
        Assert.Equal(30, small.Vocabulary.Count);
        var full = BpeTokenizer.Train(corpus, 1000);
        Assert.Single(full.Encode("unbelievable"));
        Assert.Equal(corpus, full.Decode(full.Encode(corpus)));
        var copy = new BpeTokenizer(full.Vocabulary, full.Merges);
        Assert.Equal(full.Encode(corpus), copy.Encode(corpus));
        Assert.Throws<ArgumentException>(() => BpeTokenizer.Train("   ", 10));
        Assert.Throws<ArgumentException>(() => new BpeTokenizer(["a"], []));
    }
}

public class ReinforcementLearningTests
{
    static readonly string[] Map = ["...G", ".#.X", "S..."];

    [Fact]
    public void ValueIterationSatisfiesTheBellmanEquationAndAvoidsThePit()
    {
        var world = new GridWorld<double>(Map, new() { Slip = 0.2 });
        var v = ReinforcementLearning.ValueIteration(world);
        for (int s = 0; s < world.States; s++)
            for (int a = 0; a < 4; a++)
                Assert.Equal(world.Transitions(s, a).Sum(t => t.Probability * (t.Reward + (t.Done ? 0 : 0.99 * v.Value(t.Next)))), v[s, a], 9);
        Assert.Equal(1, v.Best(2));      // next to the goal: go right
        Assert.Equal(0, v.Best(6));      // left of the pit: go up, although it may slip into the pit
        Assert.Equal(3, v.Best(11));     // below the pit: take the long way round
    }

    [Fact]
    public void QLearningIsExactInADeterministicCorridor()
    {
        var world = new GridWorld<double>(["S..G"], new() { StepReward = 0 });
        var (q, returns) = ReinforcementLearning.QLearning(world, new() { Episodes = 500, StepPower = 0.5, Exploration = 0.5, Discount = 0.9 });
        var exact = ReinforcementLearning.ValueIteration(world, new() { Discount = 0.9 });
        Assert.Equal(0.81, exact.Value(0), 12);
        for (int s = 0; s < 3; s++) Assert.Equal(exact.Value(s), q.Value(s), 6);
        Assert.All(returns, r => Assert.Equal(1, r));
    }

    [Fact]
    public void QLearningFindsTheOptimalRouteWithoutKnowingTheLaw()
    {
        var world = new GridWorld<double>(Map);
        var (q, returns) = ReinforcementLearning.QLearning(world, new() { Episodes = 4000, Exploration = 0.2, Seed = 1 });
        var exact = ReinforcementLearning.ValueIteration(world);
        Assert.Equal(exact.Value(world.Start), q.Value(world.Start), 2);
        for (int s = world.Start, n = 0; n < 5; n++)    // the greedy route is the shortest one: five moves
        {
            var t = world.Transitions(s, q.Best(s))[0];
            Assert.Equal(n == 4, t.Done);
            s = t.Next;
        }
        Assert.True(returns.TakeLast(500).Average() > returns.Take(50).Average());
    }

    [Fact]
    public void InvalidWorldsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => new GridWorld<double>(["..G"]));
        Assert.Throws<ArgumentException>(() => new GridWorld<double>(["S.?"]));
        Assert.Throws<ArgumentOutOfRangeException>(() => ReinforcementLearning.ValueIteration(new GridWorld<double>(["SG"]), new() { Discount = 0 }));
    }
}

public class VectorSearchTests
{
    static double[][] Points(int n, int d, int seed)
    {
        var r = new Random(seed);
        return Enumerable.Range(0, n).Select(_ => Enumerable.Range(0, d).Select(_ => r.NextDouble() * 2 - 1).ToArray()).ToArray();
    }

    [Theory]
    [InlineData(VectorDistance.Euclidean)]
    [InlineData(VectorDistance.Cosine)]
    public void ApproximateSearchFindsAlmostAllTrueNeighbours(VectorDistance distance)
    {
        var exact = new ExactIndex<double>(16, distance);
        var hnsw = new HnswIndex<double>(16, distance, m: 16, efConstruction: 100);
        foreach (var p in Points(3000, 16, 1)) { exact.Add(p); hnsw.Add(p); }
        double Recall(int ef)
        {
            hnsw.EfSearch = ef;
            return Points(100, 16, 2).Average(q => exact.Search(q, 10).Select(x => x.Id).Intersect(hnsw.Search(q, 10).Select(x => x.Id)).Count() / 10.0);
        }
        double low = Recall(10), high = Recall(200);
        Assert.True(high >= 0.98, $"{high}");
        Assert.True(low < high, $"{low} {high}");
    }

    [Fact]
    public void SmallCollectionsAreExactAndOrdered()
    {
        var index = new HnswIndex<float>(2);
        Assert.Empty(index.Search([0, 0], 3));
        float[][] points = [[0, 0], [1, 0], [0, 2], [5, 5], [1, 0]];
        foreach (var p in points) index.Add(p);
        Assert.Equal([1, 4, 0], index.Search([1.1f, 0], 3).Select(x => x.Id));
        Assert.Equal(5, index.Search([0, 0], 10).Length);
        Assert.Throws<ArgumentException>(() => index.Add([1f]));
        Assert.Throws<ArgumentException>(() => index.Add([float.NaN, 0]));
        Assert.Throws<ArgumentException>(() => new ExactIndex<float>(2, VectorDistance.Cosine).Add([0f, 0]));
    }

    [Fact]
    public void ManyCopiesOfTheSameVectorDoNotBreakTheGraph()
    {
        var index = new HnswIndex<double>(3, m: 4);
        for (int i = 0; i < 200; i++) index.Add([1, 1, 1]);
        index.Add([9, 9, 9]);
        Assert.Equal(200, index.Search([9, 9, 9], 1)[0].Id);
    }
}
