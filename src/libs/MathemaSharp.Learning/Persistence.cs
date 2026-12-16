// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using System.Text.Json;
using MathemaSharp.Serialization;
using static MathemaSharp.Serialization.ModelJson;

namespace MathemaSharp.Learning;

public sealed partial class RegressionTree<T>
{
    const string Kind = "regression-tree";

    public void Save(Stream stream) => ModelJson.Save(stream, Kind, typeof(T), Write);

    public void Save(string path) => SaveFile(path, Save);

    public static RegressionTree<T> Load(Stream stream) => ModelJson.Load(stream, Kind, typeof(T), Read);

    public static RegressionTree<T> Load(string path)
    {
        using var stream = File.OpenRead(path);
        return Load(stream);
    }

    internal void Write(Utf8JsonWriter writer)
    {
        writer.WriteNumber("features", FeatureCount);
        writer.Objects("nodes", nodes, n =>
        {
            writer.WriteNumber("feature", n.Feature);
            writer.Number("threshold", n.Threshold);
            writer.WriteBoolean("missingLeft", n.MissingLeft);
            writer.WriteNumber("left", n.Left);
            writer.WriteNumber("right", n.Right);
            writer.Number("value", n.Value);
            writer.Number("gain", n.Gain);
            writer.WriteNumber("samples", n.Samples);
        });
    }

    internal static RegressionTree<T> Read(JsonElement e)
    {
        int features = e.Integer("features");
        var nodes = e.Items("nodes").Select(n => new TreeNode<T>(n.Integer("feature"), n.Number<T>("threshold"), n.Flag("missingLeft"),
            n.Integer("left"), n.Integer("right"), n.Number<T>("value"), n.Number<T>("gain"), n.Integer("samples"))).ToArray();
        Require(features > 0 && nodes.Length > 0, "A tree has features and nodes.");
        for (int i = 0; i < nodes.Length; i++)
        {
            var n = nodes[i];
            // a child comes after its parent: otherwise a prediction could go round for ever
            Require(n.IsLeaf || (n.Feature < features && n.Left > i && n.Left < nodes.Length && n.Right > i && n.Right < nodes.Length),
                "A node of the tree points outside it.");
        }
        return new(nodes, features);
    }
}

public sealed partial class BoostedTrees<T>
{
    const string Kind = "boosted-trees";

    public void Save(Stream stream) => ModelJson.Save(stream, Kind, typeof(T), writer =>
    {
        writer.WriteNumber("features", FeatureCount);
        writer.WriteString("loss", Loss.ToString());
        writer.Number("initialScore", InitialScore);
        writer.Number("learningRate", LearningRate);
        writer.Numbers<T>("trainingLoss", TrainingLoss.ToArray());
        writer.Numbers<T>("validationLoss", ValidationLoss.ToArray());
        writer.Objects("trees", trees, tree => tree.Write(writer));
    });

    public void Save(string path) => SaveFile(path, Save);

    public static BoostedTrees<T> Load(Stream stream) => ModelJson.Load(stream, Kind, typeof(T), e =>
    {
        int features = e.Integer("features");
        var loss = Enum.Parse<BoostingLoss>(e.GetProperty("loss").GetString()!);
        Require(Enum.IsDefined(loss), "Unknown loss.");
        var trees = e.Items("trees").Select(RegressionTree<T>.Read).ToArray();
        Require(features > 0 && trees.All(t => t.FeatureCount == features), "The trees and the model disagree on the features.");
        return new BoostedTrees<T>(trees, features, loss, e.Number<T>("initialScore"), e.Number<T>("learningRate"),
            e.Numbers<T>("trainingLoss"), e.Numbers<T>("validationLoss"));
    });

    public static BoostedTrees<T> Load(string path)
    {
        using var stream = File.OpenRead(path);
        return Load(stream);
    }
}

public sealed partial class FactorModel<T>
{
    const string Kind = "matrix-factorization";

    public void Save(Stream stream) => ModelJson.Save(stream, Kind, typeof(T), writer =>
    {
        writer.WriteNumber("factors", Factors);
        writer.WriteBoolean("biases", biases);
        writer.Number("mean", Mean);
        writer.Numbers<T>("objective", Objective.ToArray());
        writer.Objects("users", users.Zip(rated), u =>
        {
            writer.Numbers<T>("vector", u.First);
            writer.Integers("rated", u.Second);
        });
        writer.Objects("items", items, v => writer.Numbers<T>("vector", v));
    });

    public void Save(string path) => SaveFile(path, Save);

    public static FactorModel<T> Load(Stream stream) => ModelJson.Load(stream, Kind, typeof(T), e =>
    {
        int factors = e.Integer("factors");
        bool biases = e.Flag("biases");
        var saved = e.Items("users");
        var users = saved.Select(u => u.Numbers<T>("vector")).ToArray();
        var rated = saved.Select(u => u.GetProperty("rated").Integers()).ToArray();
        var items = e.Items("items").Select(v => v.Numbers<T>("vector")).ToArray();
        int width = factors + (biases ? 1 : 0);
        Require(factors >= 0 && users.All(v => v.Length == width) && items.All(v => v.Length == width), "A vector has the wrong length.");
        Require(rated.All(r => r.All(i => i >= 0 && i < items.Length)), "A rated item does not exist.");
        return new FactorModel<T>(users, items, rated, e.Number<T>("mean"), factors, biases, e.Numbers<T>("objective"));
    });

    public static FactorModel<T> Load(string path)
    {
        using var stream = File.OpenRead(path);
        return Load(stream);
    }
}

public sealed partial class ActionValues<T>
{
    const string Kind = "action-values";

    public void Save(Stream stream) => ModelJson.Save(stream, Kind, typeof(T), writer =>
    {
        writer.WriteNumber("actions", Actions);
        writer.Numbers<T>("values", q);
    });

    public void Save(string path) => SaveFile(path, Save);

    public static ActionValues<T> Load(Stream stream) => ModelJson.Load(stream, Kind, typeof(T), e =>
    {
        int actions = e.Integer("actions");
        var values = e.Numbers<T>("values");
        Require(actions > 0 && values.Length % actions == 0, "One value for each state and action is expected.");
        return new ActionValues<T>(values, actions);
    });

    public static ActionValues<T> Load(string path)
    {
        using var stream = File.OpenRead(path);
        return Load(stream);
    }
}

public sealed partial class BpeTokenizer
{
    const string Kind = "bpe-tokenizer";

    public void Save(Stream stream) => ModelJson.Save(stream, Kind, null, writer =>
    {
        writer.WriteStartArray("vocabulary");
        foreach (var token in vocabulary) writer.WriteStringValue(token);
        writer.WriteEndArray();
        writer.Objects("merges", merges, m =>
        {
            writer.WriteString("left", m.Left);
            writer.WriteString("right", m.Right);
        });
    });

    public void Save(string path) => SaveFile(path, Save);

    public static BpeTokenizer Load(Stream stream) => ModelJson.Load(stream, Kind, null, e => new BpeTokenizer(
        e.Items("vocabulary").Select(t => t.GetString()!),
        e.Items("merges").Select(m => (m.GetProperty("left").GetString()!, m.GetProperty("right").GetString()!))));

    public static BpeTokenizer Load(string path)
    {
        using var stream = File.OpenRead(path);
        return Load(stream);
    }
}

public sealed partial class ExactIndex<T>
{
    const string Kind = "exact-index";

    public void Save(Stream stream) => ModelJson.Save(stream, Kind, typeof(T), writer =>
    {
        writer.WriteNumber("dimension", Dimension);
        writer.WriteString("distance", Metric.ToString());
        writer.Objects("vectors", Vectors, v => writer.Numbers<T>("values", v));
    });

    public void Save(string path) => SaveFile(path, Save);

    public static ExactIndex<T> Load(Stream stream) => ModelJson.Load(stream, Kind, typeof(T), e =>
    {
        var index = new ExactIndex<T>(e.Integer("dimension"), Enum.Parse<VectorDistance>(e.GetProperty("distance").GetString()!));
        index.Restore(e);
        return index;
    });

    public static ExactIndex<T> Load(string path)
    {
        using var stream = File.OpenRead(path);
        return Load(stream);
    }
}

public sealed partial class HnswIndex<T>
{
    const string Kind = "hnsw-index";

    public void Save(Stream stream) => ModelJson.Save(stream, Kind, typeof(T), writer =>
    {
        writer.WriteNumber("dimension", Dimension);
        writer.WriteString("distance", Metric.ToString());
        writer.WriteNumber("m", m);
        writer.WriteNumber("efConstruction", efConstruction);
        writer.WriteNumber("efSearch", EfSearch);
        writer.WriteNumber("seed", seed);
        writer.WriteNumber("entry", entry);
        writer.Objects("vectors", Enumerable.Range(0, Count), id =>
        {
            writer.Numbers<T>("values", Vectors[id]);
            writer.WriteStartArray("links");
            foreach (var level in links[id])
            {
                writer.WriteStartArray();
                foreach (int n in level) writer.WriteNumberValue(n);
                writer.WriteEndArray();
            }
            writer.WriteEndArray();
        });
    });

    public void Save(string path) => SaveFile(path, Save);

    /// <summary>The graph comes back as it was, and vectors added afterwards are linked as they would have been without the save.</summary>
    public static HnswIndex<T> Load(Stream stream) => ModelJson.Load(stream, Kind, typeof(T), e =>
    {
        var index = new HnswIndex<T>(e.Integer("dimension"), Enum.Parse<VectorDistance>(e.GetProperty("distance").GetString()!),
            e.Integer("m"), e.Integer("efConstruction"), e.Integer("seed")) { EfSearch = e.Integer("efSearch") };
        index.Restore(e);
        foreach (var v in e.Items("vectors"))
            index.links.Add(v.Items("links").Select(level => level.Integers().ToList()).ToArray());
        index.entry = e.Integer("entry");
        int count = index.Count;
        Require(count == 0 ? index.entry == -1 : index.entry >= 0 && index.entry < count, "The entry point does not exist.");
        Require(index.links.All(l => l.Length > 0 && l.Length <= index.links[index.entry].Length), "A vector has a wrong number of levels.");
        foreach (var levels in index.links)
            for (int l = 0; l < levels.Length; l++)
                Require(levels[l].All(n => n >= 0 && n < count && index.links[n].Length > l), "A link points to a vector that is not on that level.");
        for (int i = 0; i < count; i++) index.random.NextDouble();   // one draw chose the level of each vector
        return index;
    });

    public static HnswIndex<T> Load(string path)
    {
        using var stream = File.OpenRead(path);
        return Load(stream);
    }
}
