using MathemaSharp.Arrays;

namespace MathemaSharp.Arrays.Tests;

public class ViewTests
{
    static readonly NDArray<int> Grid = NDArray<int>.Wrap(Enumerable.Range(0, 12).ToArray(), 3, 4);

    [Fact]
    public void Views_share_the_buffer()
    {
        var values = Enumerable.Range(0, 6).ToArray();
        var a = NDArray<int>.Wrap(values, 2, 3);
        a.Transpose()[2, 1] = 100;
        Assert.Equal(100, values[5]);
        var backwards = a.View(Selector.Slice(step: -1));
        backwards[0, 0] = 200;
        Assert.Equal(200, values[3]);
        Assert.Same(values, backwards.Buffer);
        Assert.True(backwards.Strides[0] < 0);
    }

    [Fact]
    public void Selectors_follow_csharp_and_python()
    {
        Assert.Equal([1, 5, 9], Grid.View(.., 1).ToArray());
        Assert.Equal([8, 9, 10, 11], Grid.View(^1).ToArray());
        Assert.Equal([1, 2, 5, 6, 9, 10], Grid.View(.., 1..3).ToArray());
        Assert.Equal([3, 2, 1, 0], Grid.View(0, Selector.Slice(step: -1)).ToArray());
        Assert.Equal([1, 3], Grid.View(0, Selector.Slice(-3, 100, 2)).ToArray());
        Assert.Empty(Grid.View(0, Selector.Slice(3, 1)).ToArray());
        Assert.Equal([1, 4], Grid.View(1, Selector.NewAxis).Shape.ToArray());
        Assert.Equal(6, Grid.View(1, 2).Item);
        Assert.Equal(0, Grid.View(1, 2).Rank);
    }

    [Fact]
    public void Bad_views_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new NDArray<int>(new int[6], [2, 3], [3, 2]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NDArray<int>(new int[6], [6], [-1], 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => Grid.View(3));
        Assert.Throws<ArgumentOutOfRangeException>(() => (Selector)(-1));
        Assert.Throws<ArgumentException>(() => Grid.View(0, 0, 0));
        Assert.Throws<ArgumentException>(() => Grid.Reshape(5, 2));
        Assert.Throws<ArgumentException>(() => Grid.Transpose(0, 0));
    }

    [Fact]
    public void Rank_zero_and_empty_arrays_work()
    {
        var scalar = NDArray<double>.Scalar(2);
        Assert.Equal(0, scalar.Rank);
        Assert.Equal(1, scalar.Size);
        Assert.Equal([2.0], scalar.ToArray());
        var empty = NDArray<double>.Zeros(0, 3);
        Assert.Empty(empty.ToArray());
        Assert.Empty(empty.Transpose().Flip(0).Copy().ToArray());
        Assert.Equal([0, 3], (empty + scalar).Shape.ToArray());
    }

    [Fact]
    public void Reshape_is_a_view_when_the_strides_allow_it()
    {
        var reshaped = Grid.Reshape(2, -1);
        Assert.Same(Grid.Buffer, reshaped.Buffer);
        Assert.Same(Grid.Buffer, Grid.View(Selector.Slice(step: -1)).Reshape(3, 2, 2).Buffer);
        Assert.NotSame(Grid.Buffer, Grid.Transpose().Reshape(12).Buffer);
    }

    [Fact]
    public void Random_views_read_like_the_reference_and_survive_reshaping()
    {
        var random = new Random(1);
        for (int trial = 0; trial < 3000; trial++)
        {
            var a = Reference.RandomView(random, Reference.RandomShape(random), r => r.Next(-100, 100));
            var values = Reference.Values(a);
            Assert.Equal(values, a.ToArray());
            Assert.Equal(values, a.Copy().ToArray());
            if (a.Size == 0) continue;
            var shape = random.Next(3) switch { 0 => [a.Size], 1 => [1, a.Size, 1], _ => a.Shape.ToArray().Reverse().ToArray() };
            Assert.Equal(values, a.Reshape(shape).ToArray());
            var other = a.Transpose().Reshape(shape);
            Assert.Equal(Reference.Values(a.Transpose()), other.ToArray());
        }
    }

    [Fact]
    public void Concatenate_and_stack()
    {
        var a = NDArray<int>.From(new int[,] { { 1, 2 }, { 3, 4 } });
        var rows = Combine.Concatenate([a, a.Transpose().View(1..)], 0);
        Assert.Equal([3, 2], rows.Shape.ToArray());
        Assert.Equal([1, 2, 3, 4, 2, 4], rows.ToArray());
        var columns = Combine.Concatenate([a, a.View(.., 0..1).Flip(0)], 1);
        Assert.Equal([2, 3], columns.Shape.ToArray());
        Assert.Equal([1, 2, 3, 3, 4, 1], columns.ToArray());
        var stacked = Combine.Stack([a, a.Transpose()], 0);
        Assert.Equal([2, 2, 2], stacked.Shape.ToArray());
        Assert.Equal([1, 2, 3, 4, 1, 3, 2, 4], stacked.ToArray());
    }
}
