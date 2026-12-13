using MathemaSharp.Arrays;

namespace MathemaSharp.Arrays.Tests;

/// <summary>Moving and repeating elements. The expected values are those NumPy 2.5.3 gives for the same calls.</summary>
public class RearrangeTests
{
    static NDArray<int> Small() => NDArray<int>.From([0, 1, 2, 3, 4, 5], 2, 3);

    static void Is(NDArray<int> a, int[] shape, int[] values)
    {
        Assert.Equal(shape, a.Shape.ToArray());
        Assert.Equal(values, a.ToArray());
    }

    [Fact]
    public void Roll_along_an_axis_and_over_the_elements()
    {
        Is(Small().Roll(1, 1), [2, 3], [2, 0, 1, 5, 3, 4]);
        Is(Small().Roll(-2), [2, 3], [2, 3, 4, 5, 0, 1]);
        Is(NDArray<int>.Zeros(0, 3).Roll(1), [0, 3], []);
    }

    [Fact]
    public void Tile_and_repeat()
    {
        Is(Small().Tile(2, 1, 2), [2, 2, 6], [0, 1, 2, 0, 1, 2, 3, 4, 5, 3, 4, 5, 0, 1, 2, 0, 1, 2, 3, 4, 5, 3, 4, 5]);
        Is(Small().Repeat(2, 1), [2, 6], [0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5]);
        Is(Small().Repeat(2), [12], [0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5]);
        Assert.Throws<ArgumentOutOfRangeException>(() => Small().Tile(-1));
    }

    [Fact]
    public void Take_along_an_axis_of_a_view()
        => Is(Small().TakeAlong(1, [2, 0, 0]), [2, 3], [2, 0, 0, 5, 3, 3]);

    [Theory]
    [InlineData(PadMode.Edge, new[] { 1, 1, 1, 1, 1, 2, 3, 3, 3, 3, 3, 3 })]
    [InlineData(PadMode.Reflect, new[] { 1, 2, 3, 2, 1, 2, 3, 2, 1, 2, 3, 2 })]
    [InlineData(PadMode.Symmetric, new[] { 3, 3, 2, 1, 1, 2, 3, 3, 2, 1, 1, 2 })]
    [InlineData(PadMode.Wrap, new[] { 3, 1, 2, 3, 1, 2, 3, 1, 2, 3, 1, 2 })]
    public void Pads_longer_than_the_array_repeat_the_pattern(PadMode mode, int[] expected)
        => Is(NDArray<int>.Vector(1, 2, 3).Pad([(4, 5)], mode), [12], expected);

    [Fact]
    public void Pad_with_a_constant()
        => Is(Small().Pad([(1, 0), (0, 2)], 9), [3, 5], [9, 9, 9, 9, 9, 0, 1, 2, 9, 9, 3, 4, 5, 9, 9]);

    [Fact]
    public void Copy_into_a_view_broadcasts_and_reads_an_overlapping_source_first()
    {
        var a = NDArray<int>.From([0, 1, 2, 3, 4, 5], 2, 3);
        a.Narrow(1, 1, 2).CopyFrom(a.Narrow(1, 0, 2));
        Is(a, [2, 3], [0, 0, 1, 3, 3, 4]);
        a.Flip(1).CopyFrom(NDArray<int>.Vector(7, 8, 9));
        Is(a, [2, 3], [9, 8, 7, 9, 8, 7]);
        Assert.Throws<ArgumentException>(() => a.CopyFrom(NDArray<int>.Vector(1, 2)));
        Assert.Throws<ArgumentOutOfRangeException>(() => a.Narrow(0, 1, 2));
    }
}
