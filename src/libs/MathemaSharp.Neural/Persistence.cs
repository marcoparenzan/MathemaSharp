// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using System.Text.Json;
using MathemaSharp.Serialization;
using static MathemaSharp.Serialization.ModelJson;

namespace MathemaSharp.Neural;

/// <summary>
/// The parameters of any module on their own, for a network assembled by hand: build it again with the same sizes, then load.
/// <see cref="TinyGpt{T}"/>, <see cref="Diffusion{T}"/> and <see cref="PolicyGradient{T}"/> save their options too and need no rebuilding.
/// Only the parameters are kept: not the state of an optimiser nor of a random generator, so a training resumed from a file
/// does not repeat, step by step, the one that was never stopped.
/// </summary>
public static class ModelParameters
{
    const string Kind = "parameters";

    public static void SaveParameters<T>(this IModule<T> module, Stream stream) where T : IFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(module);
        ModelJson.Save(stream, Kind, typeof(T), writer => Write(writer, module));
    }

    public static void SaveParameters<T>(this IModule<T> module, string path) where T : IFloatingPointIeee754<T>
        => SaveFile(path, stream => module.SaveParameters(stream));

    /// <summary>Replaces the values of the parameters. The module must have the shapes of the saved one; on any mismatch nothing changes.</summary>
    public static void LoadParameters<T>(this IModule<T> module, Stream stream) where T : IFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(module);
        ModelJson.Load(stream, Kind, typeof(T), e => { Read(e, module); return true; });
    }

    public static void LoadParameters<T>(this IModule<T> module, string path) where T : IFloatingPointIeee754<T>
    {
        using var stream = File.OpenRead(path);
        module.LoadParameters(stream);
    }

    internal static void Write<T>(Utf8JsonWriter writer, IModule<T> module) where T : IFloatingPointIeee754<T>
        => writer.Objects("parameters", module.Parameters, p =>
        {
            writer.Integers("shape", p.Shape.ToArray());
            writer.Numbers<T>("values", p.Value.AsSpan());
        });

    internal static void Read<T>(JsonElement e, IModule<T> module) where T : IFloatingPointIeee754<T>
    {
        var parameters = module.Parameters.ToArray();
        var saved = e.Items("parameters");
        Require(saved.Length == parameters.Length, $"The file has {saved.Length} parameters, the module {parameters.Length}.");
        var values = new T[parameters.Length][];
        for (int i = 0; i < parameters.Length; i++)
        {
            var shape = saved[i].GetProperty("shape").Integers();
            Require(parameters[i].Shape.SequenceEqual(shape), $"Parameter {i} has shape [{string.Join(", ", shape)}] in the file and [{string.Join(", ", parameters[i].Shape.ToArray())}] in the module.");
            values[i] = saved[i].Numbers<T>("values");
            Require(values[i].Length == parameters[i].Size, $"Parameter {i} has the wrong number of values.");
        }
        for (int i = 0; i < parameters.Length; i++) values[i].CopyTo(parameters[i].Value.AsSpan());
    }
}

public sealed partial class TinyGpt<T>
{
    const string Kind = "tiny-gpt";

    public void Save(Stream stream) => ModelJson.Save(stream, Kind, typeof(T), writer =>
    {
        writer.WriteNumber("vocabulary", Options.Vocabulary);
        writer.WriteNumber("context", Options.Context);
        writer.WriteNumber("width", Options.Width);
        writer.WriteNumber("heads", Options.Heads);
        writer.WriteNumber("blocks", Options.Blocks);
        writer.WriteNumber("seed", Options.Seed);
        ModelParameters.Write(writer, this);
    });

    public void Save(string path) => SaveFile(path, Save);

    public static TinyGpt<T> Load(Stream stream) => ModelJson.Load(stream, Kind, typeof(T), e =>
    {
        var model = new TinyGpt<T>(new GptOptions(e.Integer("vocabulary"), e.Integer("context"), e.Integer("width"),
            e.Integer("heads"), e.Integer("blocks"), e.Integer("seed")));
        ModelParameters.Read(e, model);
        return model;
    });

    public static TinyGpt<T> Load(string path)
    {
        using var stream = File.OpenRead(path);
        return Load(stream);
    }
}

public sealed partial class Diffusion<T>
{
    const string Kind = "diffusion";

    public void Save(Stream stream) => ModelJson.Save(stream, Kind, typeof(T), writer =>
    {
        writer.WriteNumber("dimension", options.Dimension);
        writer.WriteNumber("steps", options.Steps);
        writer.WriteNumber("hidden", options.Hidden);
        writer.WriteNumber("seed", options.Seed);
        writer.Number("firstBeta", options.FirstBeta);
        writer.Number("lastBeta", options.LastBeta);
        ModelParameters.Write(writer, this);
    });

    public void Save(string path) => SaveFile(path, Save);

    /// <summary>The loaded model samples like the saved one. Its draws for further training start again from the seed.</summary>
    public static Diffusion<T> Load(Stream stream) => ModelJson.Load(stream, Kind, typeof(T), e =>
    {
        var model = new Diffusion<T>(new DiffusionOptions<T>(e.Integer("dimension"), e.Integer("steps"), e.Integer("hidden"), e.Integer("seed"))
        {
            FirstBeta = e.Number<T>("firstBeta"),
            LastBeta = e.Number<T>("lastBeta"),
        });
        ModelParameters.Read(e, model);
        return model;
    });

    public static Diffusion<T> Load(string path)
    {
        using var stream = File.OpenRead(path);
        return Load(stream);
    }
}

public sealed partial class PolicyGradient<T>
{
    const string Kind = "policy-gradient";

    public void Save(Stream stream) => ModelJson.Save(stream, Kind, typeof(T), writer =>
    {
        writer.WriteNumber("observations", options.Observations);
        writer.WriteNumber("actions", options.Actions);
        writer.WriteNumber("hidden", options.Hidden);
        writer.WriteNumber("seed", options.Seed);
        writer.Number("learningRate", options.LearningRate);
        writer.Number("discount", options.Discount);
        ModelParameters.Write(writer, this);
    });

    public void Save(string path) => SaveFile(path, Save);

    /// <summary>The loaded policy gives the same probabilities. The optimiser and the random draws start afresh.</summary>
    public static PolicyGradient<T> Load(Stream stream) => ModelJson.Load(stream, Kind, typeof(T), e =>
    {
        var model = new PolicyGradient<T>(new PolicyGradientOptions<T>(e.Integer("observations"), e.Integer("actions"), e.Integer("hidden"), e.Integer("seed"))
        {
            LearningRate = e.Number<T>("learningRate"),
            Discount = e.Number<T>("discount"),
        });
        ModelParameters.Read(e, model);
        return model;
    });

    public static PolicyGradient<T> Load(string path)
    {
        using var stream = File.OpenRead(path);
        return Load(stream);
    }
}
