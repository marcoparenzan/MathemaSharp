// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Globalization;
using System.Numerics;
using MathemaSharp.Arrays;
using Xunit;

namespace MathemaSharp.Learning.Tests;

public sealed class PersistenceTests
{
    static TModel Copy<TModel>(Action<Stream> save, Func<Stream, TModel> load)
    {
        var stream = new MemoryStream();
        save(stream);
        return load(new MemoryStream(stream.ToArray()));
    }

    static void Boosting<T>() where T : IFloatingPointIeee754<T>
    {
        var random = new Random(1);
        var values = new T[60 * 2];
        var y = new T[60];
        for (int i = 0; i < values.Length; i++) values[i] = i % 17 == 0 ? T.NaN : T.CreateChecked(random.NextDouble());
        for (int i = 0; i < y.Length; i++) y[i] = T.CreateChecked(random.NextDouble());
        var x = NDArray<T>.Wrap(values, 60, 2);
        var model = GradientBoosting.Fit<T>(x, y, new() { Rounds = 5 });
        var loaded = Copy(model.Save, BoostedTrees<T>.Load);
        Assert.Equal(model.Predict(x), loaded.Predict(x));
        Assert.Equal(model.TrainingLoss, loaded.TrainingLoss);
        Assert.Equal(model.GainImportance(), loaded.GainImportance());

        var tree = RegressionTree.Fit<T>(x, y);
        Assert.Equal(tree.Predict(x), Copy(tree.Save, RegressionTree<T>.Load).Predict(x));
    }

    [Fact]
    public void TreesPredictTheSameAfterLoadingInEveryNumberFormat()
    {
        Boosting<float>(); Boosting<double>(); Boosting<Half>(); Boosting<Decimal32>(); Boosting<Decimal64>(); Boosting<Decimal128>();
    }

    [Fact]
    public void TheCultureOfTheMachinePlaysNoPart()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            var model = ReinforcementLearning.ValueIteration(new GridWorld<Decimal128>(["S..", ".#.", "..G"]));
            CultureInfo.CurrentCulture = new CultureInfo("it-IT");
            var stream = new MemoryStream();
            model.Save(stream);
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var loaded = ActionValues<Decimal128>.Load(new MemoryStream(stream.ToArray()));
            for (int s = 0; s < 9; s++)
                for (int a = 0; a < 4; a++) Assert.Equal(model[s, a], loaded[s, a]);
        }
        finally { CultureInfo.CurrentCulture = previous; }
    }

    [Fact]
    public void AFactorModelKeepsItsPredictionsAndRecommendations()
    {
        Rating<double>[] ratings = [new(0, 0, 5), new(0, 1, 3), new(1, 0, 4), new(1, 2, 1), new(2, 1, 2), new(2, 2, 5)];
        var model = MatrixFactorization.FitAls(ratings, 4, 3, new() { Factors = 2 });
        var loaded = Copy(model.Save, FactorModel<double>.Load);
        for (int u = 0; u < 4; u++)
        {
            Assert.Equal(model.Recommend(u, 3), loaded.Recommend(u, 3));
            for (int i = 0; i < 3; i++) Assert.Equal(model.Predict(u, i), loaded.Predict(u, i));
        }
    }

    [Fact]
    public void ATokenizerEncodesTheSameAfterLoading()
    {
        var model = BpeTokenizer.Train("low lower lowest newer newest città città", 40);
        var loaded = Copy(model.Save, BpeTokenizer.Load);
        Assert.Equal(model.Vocabulary, loaded.Vocabulary);
        Assert.Equal(model.Encode("lowest città unseen"), loaded.Encode("lowest città unseen"));
    }

    [Theory]
    [InlineData(VectorDistance.Euclidean)]
    [InlineData(VectorDistance.Cosine)]
    public void AnIndexAnswersTheSameAndGrowsTheSame(VectorDistance distance)
    {
        var random = new Random(3);
        float[][] data = Enumerable.Range(0, 400).Select(_ => Enumerable.Range(0, 8).Select(_ => random.NextSingle() - 0.5f).ToArray()).ToArray();
        var whole = new HnswIndex<float>(8, distance, m: 4, seed: 5) { EfSearch = 20 };
        var exact = new ExactIndex<float>(8, distance);
        foreach (var v in data.Take(200)) { whole.Add(v); exact.Add(v); }
        var loaded = Copy(whole.Save, HnswIndex<float>.Load);
        Assert.Equal(20, loaded.EfSearch);
        foreach (var v in data.Skip(200)) { whole.Add(v); loaded.Add(v); }
        foreach (var q in data.Take(30)) Assert.Equal(whole.Search(q, 5), loaded.Search(q, 5));
        Assert.Equal(exact.Search(data[7], 5), Copy(exact.Save, ExactIndex<float>.Load).Search(data[7], 5));
        Assert.Empty(Copy(new HnswIndex<float>(8).Save, HnswIndex<float>.Load).Search(data[0], 3));
    }

    [Fact]
    public void AWrongOrDamagedFileIsRefused()
    {
        var tree = RegressionTree.Fit<double>(NDArray<double>.From([0.0, 1, 2, 3], 4, 1), [0.0, 0, 1, 1]);
        var stream = new MemoryStream();
        tree.Save(stream);
        string text = System.Text.Encoding.UTF8.GetString(stream.ToArray());
        static MemoryStream Bytes(string s) => new(System.Text.Encoding.UTF8.GetBytes(s));

        Assert.Throws<InvalidDataException>(() => RegressionTree<float>.Load(Bytes(text)));      // other numbers
        Assert.Throws<InvalidDataException>(() => BoostedTrees<double>.Load(Bytes(text)));       // other model
        Assert.Throws<InvalidDataException>(() => RegressionTree<double>.Load(Bytes(text[..50])));
        Assert.Throws<InvalidDataException>(() => RegressionTree<double>.Load(Bytes("{}")));
        Assert.Throws<InvalidDataException>(() => RegressionTree<double>.Load(Bytes(text.Replace("\"version\":1", "\"version\":2"))));
        // a root that is its own child would loop for ever
        Assert.Throws<InvalidDataException>(() => RegressionTree<double>.Load(Bytes(text.Replace("\"left\":1,", "\"left\":0,"))));
    }

    [Fact]
    public void SavingToAPathReplacesTheFileAndLeavesNothingElse()
    {
        var folder = Directory.CreateTempSubdirectory("mathemasharp-model-");
        try
        {
            var path = Path.Combine(folder.FullName, "tokens.json");
            BpeTokenizer.Train("aa aa", 10).Save(path);
            var second = BpeTokenizer.Train("bb bb", 10);
            second.Save(path);
            Assert.Equal(second.Vocabulary, BpeTokenizer.Load(path).Vocabulary);
            Assert.Single(folder.GetFiles());
        }
        finally { folder.Delete(true); }
    }
}
