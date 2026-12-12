// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
namespace MathemaSharp.Arrays;

/// <summary>What to take along one axis in <see cref="NDArray{T}.View"/>: one position (the axis disappears), a slice (the axis stays) or a
/// new axis of length one. An <c>int</c>, an <see cref="System.Index"/> and a <see cref="System.Range"/> convert with their C# meaning.</summary>
public readonly struct Selector
{
    enum Kind : byte { Slice, Position, NewAxis, Range }

    readonly Kind kind;
    readonly Index position;
    readonly Range range;
    readonly int? start, stop;
    readonly int step;

    Selector(Kind kind, Index position = default, Range range = default, int? start = null, int? stop = null, int step = 1)
    {
        this.kind = kind;
        this.position = position;
        this.range = range;
        this.start = start;
        this.stop = stop;
        this.step = step;
    }

    /// <summary>The whole axis.</summary>
    public static Selector All => default;

    /// <summary>A new axis of length one.</summary>
    public static Selector NewAxis => new(Kind.NewAxis);

    /// <summary>A slice with the rules of Python: bounds are clipped, a negative bound counts from the end, a negative step walks
    /// backwards. <c>Slice(step: -1)</c> reverses an axis.</summary>
    public static Selector Slice(int? start = null, int? stop = null, int step = 1)
        => step == 0 ? throw new ArgumentOutOfRangeException(nameof(step), "A slice step cannot be zero.") : new(Kind.Slice, start: start, stop: stop, step: step);

    public static implicit operator Selector(int index)
        => index >= 0 ? new(Kind.Position, position: index) : throw new ArgumentOutOfRangeException(nameof(index), "Negative index: write ^n to count from the end.");
    public static implicit operator Selector(Index index) => new(Kind.Position, position: index);
    public static implicit operator Selector(Range range) => new(Kind.Range, range: range);

    internal bool IsNewAxis => kind == Kind.NewAxis;

    // First position, number of positions (−1 for a single position) and step along an axis of the given length.
    internal (int Start, int Count, int Step) Resolve(int length)
    {
        switch (kind)
        {
            case Kind.Position:
                int at = position.GetOffset(length);
                if ((uint)at >= (uint)length) throw new ArgumentOutOfRangeException(nameof(position), $"Index {position} is outside an axis of length {length}.");
                return (at, -1, 1);
            case Kind.Range:
                var (from, size) = range.GetOffsetAndLength(length);
                return (from, size, 1);
            default:
                int stride = step == 0 ? 1 : step; // default(Selector) is the whole axis
                int first = Clip(start, stride < 0 ? length - 1 : 0, length, stride);
                int end = Clip(stop, stride < 0 ? -1 : length, length, stride);
                int count = stride < 0
                    ? (end < first ? (int)(((long)first - end - 1) / -(long)stride) + 1 : 0)
                    : (first < end ? (int)(((long)end - first - 1) / stride) + 1 : 0);
                return (first, count, stride);
        }
    }

    static int Clip(int? bound, int missing, int length, int step)
    {
        if (bound is not int value) return missing;
        if (value < 0)
        {
            value += length;
            return value < 0 ? (step < 0 ? -1 : 0) : value;
        }
        return value >= length ? (step < 0 ? length - 1 : length) : value;
    }
}
