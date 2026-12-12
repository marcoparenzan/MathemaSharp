// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using Xunit;

namespace MathemaSharp.Neural.Tests;

public class ModelTests
{
    [Fact]
    public void AttentionIsCausalAndItsRowsSumToOne()
    {
        var attention = new SelfAttention<double>(8, 2, new Random(1));
        var random = new Random(2);
        var x = Initialize.Uniform<double>(random, 5 * 8, 1);
        double[] a = attention.Forward(Tensor<double>.From(x, 1, 5, 8)).Data;
        var w = attention.Weights!;
        Assert.Equal([2, 5, 5], w.Shape.ToArray());
        for (int r = 0; r < 10; r++)
        {
            Assert.Equal(1, w.Data.AsSpan(r * 5, 5).ToArray().Sum(), 12);
            for (int j = r % 5 + 1; j < 5; j++) Assert.Equal(0, w.Data[r * 5 + j]);
        }
        var changed = (double[])x.Clone();
        for (int i = 3 * 8; i < changed.Length; i++) changed[i] += 1;     // the future of positions 0..2
        double[] b = attention.Forward(Tensor<double>.From(changed, 1, 5, 8)).Data;
        Assert.Equal(a.Take(3 * 8), b.Take(3 * 8));
        Assert.NotEqual(a.Skip(3 * 8), b.Skip(3 * 8));
    }

    [Fact]
    public void GptLearnsARepeatingSequenceThatNeedsContext()
    {
        // after "0" comes 1 or 2 depending on what preceded it: a bigram table cannot do it
        int[] text = Enumerable.Range(0, 200).Select(i => new[] { 0, 1, 0, 2 }[i % 4]).ToArray();
        var model = new TinyGpt<float>(new(Vocabulary: 3, Context: 8, Width: 16, Heads: 2, Blocks: 1, Seed: 4));
        var optimizer = new Adam<float>(model.Parameters, 0.01);
        var random = new Random(5);
        float loss = 0;
        for (int step = 0; step < 150; step++)
        {
            var starts = Enumerable.Range(0, 8).Select(_ => random.Next(text.Length - 9)).ToArray();
            optimizer.ZeroGrad();
            var l = model.Loss(starts.Select(s => text[s..(s + 8)]).ToArray(), starts.Select(s => text[(s + 1)..(s + 9)]).ToArray());
            loss = l.Item;
            l.Backward();
            optimizer.Step();
        }
        Assert.True(loss < 0.2f, $"loss {loss}");
        Assert.Equal([0, 1, 0, 2, 0, 1, 0, 2, 0, 1, 0, 2], model.Generate([0, 1], 10));
        Assert.Equal(model.Generate([0], 6, temperature: 1, seed: 3), model.Generate([0], 6, temperature: 1, seed: 3));
    }

    [Fact]
    public void DiffusionMovesNoiseOntoTheData()
    {
        // two small clusters at (±1.5, 0)
        var random = new Random(1);
        var data = Enumerable.Range(0, 400).Select(i => new[] { (i % 2 == 0 ? 1.5 : -1.5) + 0.1 * Initialize.Normal(random), 0.1 * Initialize.Normal(random) }).ToArray();
        var model = new Diffusion<float>(new(Dimension: 2, Steps: 50, Hidden: 48, LastBeta: 0.2));
        Assert.True(model.SignalKept[^1] < 0.01);
        static double Distance(double[][] points) => points.Average(p => Math.Sqrt(Math.Pow(Math.Abs(p[0]) - 1.5, 2) + p[1] * p[1]));
        double before = Distance(model.Sample(200, 2));
        var optimizer = new Adam<float>(model.Parameters, 0.005);
        for (int step = 0; step < 600; step++)
        {
            optimizer.ZeroGrad();
            model.Loss(data, 64).Backward();
            optimizer.Step();
        }
        var samples = model.Sample(200, 2);
        Assert.True(Distance(samples) < 0.45 && Distance(samples) < before / 3, $"{before} -> {Distance(samples)}");
        Assert.InRange(samples.Count(p => p[0] > 0), 60, 140);   // both clusters
    }

    [Fact]
    public void CartPoleFallsWhenPushedOneWayOnly()
    {
        var environment = new CartPole();
        environment.Reset(new Random(1));
        int steps = 0;
        for (bool done = false; !done; steps++) done = environment.Step(1).Done;
        Assert.InRange(steps, 5, 20);
    }

    sealed class Bandit : IEnvironment
    {
        int context;
        public int Observations => 2;
        public int Actions => 3;
        public double[] Reset(Random random) { context = random.Next(2); return context == 0 ? [1, 0] : [0, 1]; }
        public (double[], double, bool) Step(int action) => ([0, 0], action == (context == 0 ? 2 : 0) ? 1 : 0, true);
    }

    [Fact]
    public void PolicyGradientLearnsWhichActionPaysInEachSituation()
    {
        var agent = new PolicyGradient<double>(2, 3, hidden: 8, learningRate: 0.05);
        var environment = new Bandit();
        for (int i = 0; i < 150; i++) agent.Train(environment, 20);
        Assert.True(agent.Probabilities([1, 0])[2] > 0.95);
        Assert.True(agent.Probabilities([0, 1])[0] > 0.95);
    }
}

public class ConvolutionalTests
{
    /// <summary>Horizontal against vertical bars anywhere in the picture: the same filter must work at every position.</summary>
    [Fact]
    public void ASmallConvolutionalNetworkTellsBarsApart()
    {
        var random = new Random(1);
        (Tensor<float>, int[]) Batch(int n)
        {
            var pixels = new float[n * 64];
            var labels = new int[n];
            for (int s = 0; s < n; s++)
            {
                labels[s] = random.Next(2);
                int row = random.Next(8), col = random.Next(5);
                for (int i = 0; i < 4; i++) pixels[s * 64 + (labels[s] == 0 ? row * 8 + col + i : (col + i) * 8 + row)] = 1;
            }
            return (Tensor<float>.From(pixels, n, 1, 8, 8), labels);
        }
        var convolution = new Convolution2d<float>(1, 4, 3, new Random(2), padding: 1);
        var head = new Linear<float>(4 * 16, 2, new Random(3));
        Tensor<float> Run(Tensor<float> x) => head.Forward(convolution.Forward(x).Relu().MaxPool2d(2).Reshape(x.Shape[0], 4 * 16));
        var optimizer = new Adam<float>(convolution.Parameters.Concat(head.Parameters), 0.01);
        for (int step = 0; step < 200; step++)
        {
            var (x, y) = Batch(32);
            optimizer.ZeroGrad();
            Run(x).CrossEntropy(y).Backward();
            optimizer.Step();
        }
        var (test, expected) = Batch(200);
        var logits = Run(test).Data;
        int right = Enumerable.Range(0, 200).Count(i => (logits[2 * i + 1] > logits[2 * i] ? 1 : 0) == expected[i]);
        Assert.True(right >= 190, $"{right}/200");
    }
}
