// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using MathemaSharp.Arrays;
using Xunit;

namespace MathemaSharp.Neural.Tests;

public sealed class PersistenceTests
{
    static TModel Copy<TModel>(Action<Stream> save, Func<Stream, TModel> load)
    {
        var stream = new MemoryStream();
        save(stream);
        return load(new MemoryStream(stream.ToArray()));
    }

    static void Gpt<T>() where T : IFloatingPointIeee754<T>
    {
        var model = new TinyGpt<T>(new GptOptions(Vocabulary: 7, Context: 6, Width: 8, Heads: 2, Blocks: 1, Seed: 3));
        var optimizer = new Adam<T>(model.Parameters) { Rate = T.CreateChecked(0.01) };
        optimizer.ZeroGrad();
        model.Loss([[1, 2, 3]], [[2, 3, 4]]).Backward();
        optimizer.Step();
        var loaded = Copy(model.Save, TinyGpt<T>.Load);
        Assert.Equal(model.Options, loaded.Options);
        Assert.Equal(model.Forward([[1, 2, 3]]).Value.ToArray(), loaded.Forward([[1, 2, 3]]).Value.ToArray());
    }

    [Fact]
    public void ATrainedGptGivesTheSameScoresAfterLoadingInEveryNumberFormat()
    {
        Gpt<float>(); Gpt<double>(); Gpt<Half>(); Gpt<Decimal32>(); Gpt<Decimal64>(); Gpt<Decimal128>();
    }

    [Fact]
    public void DiffusionAndPolicyComeBackWithTheirOptions()
    {
        var diffusion = new Diffusion<double>(new DiffusionOptions<double>(2, Steps: 10, Hidden: 8, Seed: 4) { LastBeta = 0.2 });
        var loaded = Copy(diffusion.Save, Diffusion<double>.Load);
        Assert.Equal(diffusion.SignalKept, loaded.SignalKept);
        Assert.Equal(diffusion.Sample(3, seed: 9).ToArray(), loaded.Sample(3, seed: 9).ToArray());

        var policy = new PolicyGradient<double>(new PolicyGradientOptions<double>(4, 2, Hidden: 8, Seed: 6));
        policy.Train(new CartPole<double>(), 2);
        double[] observation = [0.1, -0.2, 0.03, 0.4];
        Assert.Equal(policy.Probabilities(observation), Copy(policy.Save, PolicyGradient<double>.Load).Probabilities(observation));
    }

    [Fact]
    public void ParametersGoIntoANetworkOfTheSameShape()
    {
        var model = new Perceptron<float>(new Random(1), 3, 5, 2);
        var other = new Perceptron<float>(new Random(2), 3, 5, 2);
        var x = Variable<float>.From([1f, 2, 3], 1, 3);
        var stream = new MemoryStream();
        model.SaveParameters(stream);
        other.LoadParameters(new MemoryStream(stream.ToArray()));
        Assert.Equal(model.Forward(x).Value.ToArray(), other.Forward(x).Value.ToArray());

        // the second layer differs: the first must stay untouched too
        var different = new Perceptron<float>(new Random(3), 3, 5, 4);
        var before = different.Forward(x).Value.ToArray();
        Assert.Throws<InvalidDataException>(() => different.LoadParameters(new MemoryStream(stream.ToArray())));
        Assert.Equal(before, different.Forward(x).Value.ToArray());
        Assert.Throws<InvalidDataException>(() => new Perceptron<double>(new Random(1), 3, 5, 2).LoadParameters(new MemoryStream(stream.ToArray())));
    }
}
