// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Text.Json;
using Xunit;

namespace MathemaSharp.Neural.Tests;

/// <summary>Outputs and gradients against PyTorch (fixture written by ops/GenerateNeuralOracle.py; Python is not needed here).</summary>
public class TorchOracleTests
{
    static readonly JsonElement Root = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "neural-oracle.json"))).RootElement;

    public static TheoryData<string> Cases()
    {
        var data = new TheoryData<string>();
        foreach (var c in Root.GetProperty("cases").EnumerateArray()) data.Add(c.GetProperty("name").GetString()!);
        return data;
    }

    static double[] Numbers(JsonElement e) => e.GetProperty("data").EnumerateArray().Select(v => v.GetDouble()).ToArray();
    static int[] Ints(JsonElement e) => e.EnumerateArray().Select(v => v.GetInt32()).ToArray();
    static Variable<double> Read(JsonElement e, bool parameter) =>
        parameter ? Variable<double>.Parameter(Numbers(e), Ints(e.GetProperty("shape"))) : Variable<double>.From(Numbers(e), Ints(e.GetProperty("shape")));

    static void Close(double[] expected, double[] actual, string what)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (int i = 0; i < expected.Length; i++)
            Assert.True(Math.Abs(expected[i] - actual[i]) <= 1e-10 * Math.Max(1, Math.Abs(expected[i])), $"{what}[{i}]: {actual[i]:R}, expected {expected[i]:R}");
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Agrees(string name)
    {
        var c = Root.GetProperty("cases").EnumerateArray().Single(e => e.GetProperty("name").GetString() == name);
        var args = c.GetProperty("args");
        var inputs = c.GetProperty("inputs").EnumerateArray().ToArray();
        var grads = c.GetProperty("grads").EnumerateArray().ToArray();
        if (name is "adam" or "sgd-momentum") { Optimize(name, args, inputs, grads); return; }

        var x = inputs.Select(e => Read(e, true)).ToArray();
        Variable<double> y = name switch
        {
            "add" or "add-broadcast-both" => x[0] + x[1],
            "subtract" or "subtract-broadcast-left" => x[0] - x[1],
            "multiply" or "multiply-broadcast-both" => x[0] * x[1],
            "matmul" or "matmul-shared" or "matmul-batched" or "matmul-broadcast" => x[0].MatMul(x[1]),
            "relu" => x[0].Relu(),
            "tanh" => x[0].Tanh(),
            "sigmoid" => x[0].Sigmoid(),
            "exp" => x[0].Exp(),
            "log" => x[0].Log(),
            "gelu" => x[0].Gelu(),
            "softmax" => x[0].Softmax(),
            "softmax-causal" => x[0].Softmax(causal: true),
            "logsoftmax" => x[0].LogSoftmax(),
            "crossentropy" => x[0].CrossEntropy(Ints(args.GetProperty("targets"))),
            "layernorm" => x[0].LayerNorm(x[1], x[2]),
            "conv2d" or "conv2d-stride-padding" => x[0].Conv2d(x[1], x[2], args.GetProperty("stride").GetInt32(), args.GetProperty("padding").GetInt32()),
            "maxpool2d" => x[0].MaxPool2d(args.GetProperty("size").GetInt32()),
            "permute" => x[0].Permute(Ints(args.GetProperty("axes"))).Reshape(Ints(args.GetProperty("shape"))),
            "rows" => x[0].Rows(Ints(args.GetProperty("rows"))),
            "mse" => x[0].MeanSquaredError(x[1]),
            "mean" => x[0].Mean(),
            _ => throw new InvalidOperationException(name),
        };
        Close(Numbers(c.GetProperty("output")), y.Value.ToArray(), name + " output");
        y.Multiply(Read(c.GetProperty("weight"), false)).Sum().Backward();
        for (int k = 0; k < x.Length; k++) Close(Numbers(grads[k]), x[k].Grad.ToArray(), $"{name} gradient {k}");
    }

    static void Optimize(string name, JsonElement args, JsonElement[] inputs, JsonElement[] expected)
    {
        Variable<double> x = Read(inputs[0], false), y = Read(inputs[1], false), w = Read(inputs[2], true), b = Read(inputs[3], true);
        double rate = args.GetProperty("rate").GetDouble();
        Optimizer<double> optimizer = name == "adam" ? new Adam<double>([w, b]) { Rate = rate } : new Sgd<double>([w, b], rate) { Momentum = args.GetProperty("momentum").GetDouble() };
        for (int step = 0; step < args.GetProperty("steps").GetInt32(); step++)
        {
            optimizer.ZeroGrad();
            (x.MatMul(w) + b).MeanSquaredError(y).Backward();
            optimizer.Step();
        }
        Close(Numbers(expected[0]), w.Value.ToArray(), "weight");
        Close(Numbers(expected[1]), b.Value.ToArray(), "bias");
    }
}
