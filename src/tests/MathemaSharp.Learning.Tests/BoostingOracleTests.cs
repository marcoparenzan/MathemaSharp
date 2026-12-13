// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using MathemaSharp.Arrays;
using System.Text.Json;
using Xunit;

namespace MathemaSharp.Learning.Tests;

/// <summary>Predictions on unseen rows against scikit-learn and XGBoost (fixture written by ops/GenerateBoostingOracle.py; Python is not needed here).</summary>
public class BoostingOracleTests
{
    static readonly JsonElement Root = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "boosting-oracle.json"))).RootElement;

    public static TheoryData<string> Cases()
    {
        var data = new TheoryData<string>();
        foreach (var c in Root.GetProperty("cases").EnumerateArray()) data.Add(c.GetProperty("name").GetString()!);
        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void PredictionsAgree(string name)
    {
        var c = Root.GetProperty("cases").EnumerateArray().Single(e => e.GetProperty("name").GetString() == name);
        var o = c.GetProperty("options");
        double Number(string key, double fallback) => o.TryGetProperty(key, out var v) ? v.GetDouble() : fallback;
        bool missing = o.TryGetProperty("missing", out var m) && m.GetBoolean();
        string loss = c.GetProperty("loss").GetString()!;
        NDArray<double> x = Matrix(missing ? "xMissing" : "x"), test = Matrix(missing ? "testMissing" : "test");
        double[] y = Vector(Root.GetProperty(loss == "Logistic" ? "label" : "y"));
        var tree = new TreeOptions<double>
        {
            MaxDepth = (int)Number("depth", 0), MinSamplesLeaf = (int)Number("minLeaf", 1), L2 = Number("l2", 0),
            MinChildWeight = Number("minWeight", 0), MinSplitGain = Number("gamma", 0),
        };
        double[] actual = loss == "Tree"
            ? RegressionTree.Fit(x, y, tree).Predict(test)
            : GradientBoosting.Fit(x, y, new BoostingOptions<double>
            {
                Loss = Enum.Parse<BoostingLoss>(loss), Tree = tree, Rounds = (int)Number("rounds", 0), LearningRate = Number("eta", 0.1),
                QuantileLevel = Number("level", 0.5), InitialScore = o.TryGetProperty("initial", out var s) ? s.GetDouble() : double.NaN,
            }).Predict(test);
        double[] expected = Vector(c.GetProperty("prediction"));
        double worst = expected.Zip(actual, (e, a) => Math.Abs(e - a)).Max();
        int wrong = expected.Zip(actual, (e, a) => Math.Abs(e - a)).Count(d => !(d <= c.GetProperty("tolerance").GetDouble()));
        Assert.True(wrong == 0, $"{name}: {wrong} of {expected.Length} rows differ, largest difference {worst:R}");
    }

    static double[] Vector(JsonElement e) => e.EnumerateArray().Select(v => v.GetDouble()).ToArray();

    static NDArray<double> Matrix(string key)
    {
        var rows = Root.GetProperty(key).EnumerateArray().Select(r => r.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.Null ? double.NaN : v.GetDouble()).ToArray()).ToArray();
        var a = new double[rows.Length, rows[0].Length];
        for (int i = 0; i < rows.Length; i++) for (int j = 0; j < rows[i].Length; j++) a[i, j] = rows[i][j];
        return NDArray<double>.From(a);
    }
}
