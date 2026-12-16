// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
namespace MathemaSharp.Learning;

/// <summary>
/// Byte-pair encoding of words into sub-word units (Sennrich, Haddow and Birch, 2016). Text is split at white space; a word starts as its
/// characters, the last one marked with <see cref="EndOfWord"/>; then adjacent pairs are merged in the order learned from a corpus.
/// Token 0 is <see cref="Unknown"/>, used for characters never seen in training.
/// </summary>
public sealed partial class BpeTokenizer
{
    public const string EndOfWord = "</w>";
    public const string Unknown = "<unk>";

    readonly string[] vocabulary;
    readonly Dictionary<string, int> ids;
    readonly (string Left, string Right)[] merges;
    readonly Dictionary<(string, string), int> ranks;

    /// <summary>A tokenizer from its saved parts: the tokens in id order (the first is <see cref="Unknown"/>) and the merges in order.</summary>
    public BpeTokenizer(IEnumerable<string> vocabulary, IEnumerable<(string Left, string Right)> merges)
    {
        this.vocabulary = vocabulary.ToArray();
        this.merges = merges.ToArray();
        if (this.vocabulary.Length == 0 || this.vocabulary[0] != Unknown) throw new ArgumentException($"Token 0 must be {Unknown}.", nameof(vocabulary));
        ids = new(StringComparer.Ordinal);
        for (int i = 0; i < this.vocabulary.Length; i++)
            if (!ids.TryAdd(this.vocabulary[i], i)) throw new ArgumentException($"Token '{this.vocabulary[i]}' appears twice.", nameof(vocabulary));
        ranks = [];
        for (int i = 0; i < this.merges.Length; i++)
        {
            var (l, r) = this.merges[i];
            if (!ids.ContainsKey(l + r)) throw new ArgumentException($"The merge '{l}' + '{r}' has no token.", nameof(merges));
            ranks.TryAdd((l, r), i);
        }
    }

    public IReadOnlyList<string> Vocabulary => vocabulary;
    public IReadOnlyList<(string Left, string Right)> Merges => merges;

    /// <summary>
    /// Learns merges from a corpus: each time the most frequent adjacent pair becomes a new token (ties: the pair that comes first in
    /// ordinal order). Stops at <paramref name="vocabularySize"/> tokens or when no pair occurs at least <paramref name="minimumCount"/> times.
    /// </summary>
    public static BpeTokenizer Train(string corpus, int vocabularySize, int minimumCount = 2)
    {
        ArgumentNullException.ThrowIfNull(corpus);
        ArgumentOutOfRangeException.ThrowIfLessThan(minimumCount, 1);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var word in Split(corpus)) counts[word] = counts.GetValueOrDefault(word) + 1;
        if (counts.Count == 0) throw new ArgumentException("The corpus has no words.", nameof(corpus));
        var words = counts.Select(p => (Symbols: Characters(p.Key).ToList(), Count: p.Value)).ToArray();

        var vocabulary = new List<string> { Unknown };
        vocabulary.AddRange(words.SelectMany(w => w.Symbols).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
        var known = vocabulary.ToHashSet(StringComparer.Ordinal);
        var merges = new List<(string, string)>();
        while (vocabulary.Count < vocabularySize)
        {
            var pairs = new Dictionary<(string, string), int>();
            foreach (var (symbols, count) in words)
                for (int i = 0; i + 1 < symbols.Count; i++)
                {
                    var pair = (symbols[i], symbols[i + 1]);
                    pairs[pair] = pairs.GetValueOrDefault(pair) + count;
                }
            (string, string)? best = null;
            int top = minimumCount - 1;
            foreach (var (pair, count) in pairs)
                if (count > top || (count == top && best is { } b && Compare(pair, b) < 0)) (best, top) = (pair, count);
            if (best is not { } chosen) break;
            foreach (var (symbols, _) in words) Merge(symbols, chosen);
            merges.Add(chosen);
            if (known.Add(chosen.Item1 + chosen.Item2)) vocabulary.Add(chosen.Item1 + chosen.Item2);
        }
        return new(vocabulary, merges);

        static int Compare((string, string) a, (string, string) b)
        {
            int c = string.CompareOrdinal(a.Item1, b.Item1);
            return c != 0 ? c : string.CompareOrdinal(a.Item2, b.Item2);
        }
    }

    /// <summary>The tokens of one word: merges are applied from the earliest learned to the latest.</summary>
    public IReadOnlyList<string> Tokenize(string word)
    {
        var symbols = Characters(word).ToList();
        while (symbols.Count > 1)
        {
            int best = int.MaxValue;
            (string, string) pair = default;
            for (int i = 0; i + 1 < symbols.Count; i++)
                if (ranks.TryGetValue((symbols[i], symbols[i + 1]), out int rank) && rank < best) (best, pair) = (rank, (symbols[i], symbols[i + 1]));
            if (best == int.MaxValue) break;
            Merge(symbols, pair);
        }
        return symbols;
    }

    public int[] Encode(string text) => Split(text).SelectMany(Tokenize).Select(t => ids.GetValueOrDefault(t, 0)).ToArray();

    /// <summary>The words separated by single spaces: the original white space is not kept.</summary>
    public string Decode(IEnumerable<int> tokens) => string.Concat(tokens.Select(t => vocabulary[t])).Replace(EndOfWord, " ").TrimEnd(' ');

    static string[] Split(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>The characters of a word as Unicode code points, the last with the end marker.</summary>
    static IEnumerable<string> Characters(string word)
    {
        var runes = word.EnumerateRunes().Select(r => r.ToString()).ToArray();
        if (runes.Length > 0) runes[^1] += EndOfWord;
        return runes;
    }

    static void Merge(List<string> symbols, (string Left, string Right) pair)
    {
        for (int i = 0; i + 1 < symbols.Count; i++)
            if (symbols[i] == pair.Left && symbols[i + 1] == pair.Right)
            {
                symbols[i] += symbols[i + 1];
                symbols.RemoveAt(i + 1);
            }
    }
}
