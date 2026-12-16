// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;

namespace MathemaSharp.Neural;

/// <summary>
/// Multi-head causal self-attention (Vaswani et al., 2017): softmax(Q·Kᵀ/√d)·V, every position looking at itself and at the earlier ones.
/// </summary>
public sealed class SelfAttention<T> : IModule<T> where T : IFloatingPointIeee754<T>
{
    readonly Linear<T> query, key, value, output;
    readonly int heads;

    public SelfAttention(int width, int heads, Random random)
    {
        if (heads < 1 || width % heads != 0) throw new ArgumentException("The width must be a multiple of the number of heads.", nameof(heads));
        this.heads = heads;
        query = new(width, width, random); key = new(width, width, random); value = new(width, width, random); output = new(width, width, random);
    }

    public IEnumerable<Variable<T>> Parameters => new[] { query, key, value, output }.SelectMany(l => l.Parameters);

    /// <summary>The weights of the last call, [batch · heads, length, length]: row i says how much position i looked at each position.</summary>
    public Variable<T>? Weights { get; private set; }

    public Variable<T> Forward(Variable<T> x)
    {
        if (x.Rank != 3) throw new ArgumentException("[batch, length, width] is expected.", nameof(x));
        int b = x.Shape[0], length = x.Shape[1], width = x.Shape[2], d = width / heads;
        Variable<T> Split(Variable<T> t) => t.Reshape(b, length, heads, d).Permute(0, 2, 1, 3).Reshape(b * heads, length, d);
        Variable<T> q = Split(query.Forward(x)), k = Split(key.Forward(x)), v = Split(value.Forward(x));
        var weights = q.MatMul(k.Permute(0, 2, 1)).Scale(T.One / T.Sqrt(T.CreateChecked(d))).Softmax(causal: true);
        Weights = weights;
        var mixed = weights.MatMul(v).Reshape(b, heads, length, d).Permute(0, 2, 1, 3).Reshape(b, length, width);
        return output.Forward(mixed);
    }
}

/// <summary>One transformer block: attention and a two-layer perceptron, each on a normalised copy and added back (pre-norm).</summary>
public sealed class TransformerBlock<T> : IModule<T> where T : IFloatingPointIeee754<T>
{
    readonly Normalization<T> first, second;
    readonly Linear<T> widen, narrow;

    public TransformerBlock(int width, int heads, Random random)
    {
        first = new(width); second = new(width);
        Attention = new(width, heads, random);
        widen = new(width, 4 * width, random); narrow = new(4 * width, width, random);
    }

    public SelfAttention<T> Attention { get; }

    public IEnumerable<Variable<T>> Parameters =>
        first.Parameters.Concat(Attention.Parameters).Concat(second.Parameters).Concat(widen.Parameters).Concat(narrow.Parameters);

    public Variable<T> Forward(Variable<T> x)
    {
        x += Attention.Forward(first.Forward(x));
        return x + narrow.Forward(widen.Forward(second.Forward(x)).Gelu());
    }
}

/// <summary>Sizes of a <see cref="TinyGpt{T}"/>.</summary>
public sealed record GptOptions(int Vocabulary, int Context = 32, int Width = 32, int Heads = 4, int Blocks = 2, int Seed = 0);

/// <summary>
/// A decoder-only language model of the GPT family at teaching size: token and position embeddings, transformer blocks, and a
/// final layer that gives, for every position, the scores of the next token.
/// </summary>
public sealed partial class TinyGpt<T> : IModule<T> where T : IFloatingPointIeee754<T>
{
    readonly Variable<T> tokens, positions;
    readonly Normalization<T> last;
    readonly Linear<T> head;

    public TinyGpt(GptOptions options)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(options.Vocabulary, 2);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.Context, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(options.Blocks);
        Options = options;
        var random = new Random(options.Seed);
        T spread = T.CreateChecked(0.1);
        T[] Embedding(int n) => Enumerable.Range(0, n).Select(_ => spread * Initialize.Normal<T>(random)).ToArray();
        tokens = Variable<T>.Parameter(Embedding(options.Vocabulary * options.Width), options.Vocabulary, options.Width);
        positions = Variable<T>.Parameter(Embedding(options.Context * options.Width), options.Context, options.Width);
        Blocks = Enumerable.Range(0, options.Blocks).Select(_ => new TransformerBlock<T>(options.Width, options.Heads, random)).ToArray();
        last = new(options.Width);
        head = new(options.Width, options.Vocabulary, random);
    }

    public GptOptions Options { get; }
    public IReadOnlyList<TransformerBlock<T>> Blocks { get; }

    public IEnumerable<Variable<T>> Parameters =>
        new[] { tokens, positions }.Concat(Blocks.SelectMany(b => b.Parameters)).Concat(last.Parameters).Concat(head.Parameters);

    /// <summary>For sequences of equal length, the logits [sequences · length, vocabulary].</summary>
    public Variable<T> Forward(IReadOnlyList<int[]> sequences)
    {
        if (sequences.Count == 0) throw new ArgumentException("At least one sequence is required.", nameof(sequences));
        int length = sequences[0].Length, b = sequences.Count, width = Options.Width;
        if (length < 1 || length > Options.Context || sequences.Any(s => s.Length != length))
            throw new ArgumentException("Sequences of one length, between 1 and the context, are expected.", nameof(sequences));
        var x = tokens.Rows(sequences.SelectMany(s => s).ToArray()).Reshape(b, length, width)
              + positions.Rows(Enumerable.Range(0, length).ToArray());
        foreach (var block in Blocks) x = block.Forward(x);
        return head.Forward(last.Forward(x).Reshape(b * length, width));
    }

    /// <summary>Mean cross-entropy of predicting, at every position, the token that follows.</summary>
    public Variable<T> Loss(IReadOnlyList<int[]> inputs, IReadOnlyList<int[]> next) => Forward(inputs).CrossEntropy(next.SelectMany(s => s).ToArray());

    /// <summary>Extends the prompt one token at a time with the most likely token, looking at the last
    /// <see cref="GptOptions.Context"/> tokens.</summary>
    public int[] Generate(IReadOnlyList<int> prompt, int count) => Generate(prompt, count, T.Zero);

    /// <summary>
    /// As <see cref="Generate(IReadOnlyList{int}, int)"/>; a temperature above 0 samples from softmax(logits / temperature) instead,
    /// more freely the higher it is.
    /// </summary>
    public int[] Generate(IReadOnlyList<int> prompt, int count, T temperature, int seed = 0)
    {
        ArgumentOutOfRangeException.ThrowIfZero(prompt.Count);
        if (!(temperature >= T.Zero)) throw new ArgumentOutOfRangeException(nameof(temperature));
        var random = new Random(seed);
        var result = prompt.ToList();
        int v = Options.Vocabulary;
        for (int n = 0; n < count; n++)
        {
            var window = result.Skip(Math.Max(0, result.Count - Options.Context)).ToArray();
            var logits = Forward([window]).Value.AsSpan().Slice((window.Length - 1) * v, v).ToArray();
            T max = logits[0];
            foreach (var x in logits) max = T.Max(max, x);
            if (temperature == T.Zero) { result.Add(Array.IndexOf(logits, max)); continue; }
            var p = logits.Select(x => T.Exp((x - max) / temperature)).ToArray();
            T total = T.Zero;
            foreach (var x in p) total += x;
            T u = T.CreateChecked(random.NextDouble()) * total;
            int pick = 0;
            while (pick < v - 1 && u >= p[pick]) u -= p[pick++];
            result.Add(pick);
        }
        return result.ToArray();
    }
}
