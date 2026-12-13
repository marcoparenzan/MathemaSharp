using MathemaSharp.Arrays;

namespace MathemaSharp.Arrays.Tests;

/// <summary>Positions of a view, picking by position and the indices of a mask.</summary>
public class PickingTests
{
    static NDArray<int> A => NDArray<int>.From(Enumerable.Range(0, 6).ToArray(), 2, 3);

    [Fact]
    public void Positions_follow_the_view()
    {
        var view = A.Transpose().Flip(0);
        Assert.Equal([2, 5, 1, 4, 0, 3], Picking.Positions(view.Shape, view.Strides, view.Offset));
    }

    [Fact]
    public void Gather_and_scatter_by_buffer_position()
    {
        var a = A;
        Assert.Equal([5, 0, 5], a.Gather([5, 0, 5], [3]).ToArray());
        a.Scatter([1, 3, 1], NDArray<int>.Vector(10, 20, 30));
        Assert.Equal([0, 30, 2, 20, 4, 5], a.ToArray());
    }

    [Fact]
    public void Scatter_from_the_same_buffer_reads_before_writing()
    {
        var a = A;
        a.Scatter([1, 2, 3, 4, 5, 0], a);
        Assert.Equal([5, 0, 1, 2, 3, 4], a.ToArray());
    }

    [Fact]
    public void NonZero_gives_one_array_of_indices_per_axis()
    {
        var mask = NDArray<bool>.From([false, true, false, true, false, true], 2, 3);
        var indices = mask.NonZero();
        Assert.Equal([0L, 1, 1], indices[0].ToArray());
        Assert.Equal([1L, 0, 2], indices[1].ToArray());
    }
}
