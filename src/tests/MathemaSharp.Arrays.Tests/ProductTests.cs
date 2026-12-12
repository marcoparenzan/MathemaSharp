using MathemaSharp.Arrays;

namespace MathemaSharp.Arrays.Tests;

public class ProductTests
{
    [Fact]
    public void Batched_products_of_any_layout()
    {
        var random = new Random(9);
        for (int trial = 0; trial < 500; trial++)
        {
            int m = random.Next(1, 4), k = random.Next(1, 4), n = random.Next(1, 4);
            var batch = Enumerable.Range(0, random.Next(0, 3)).Select(_ => random.Next(1, 4)).ToArray();
            var other = batch.Skip(random.Next(0, batch.Length + 1)).Select(x => random.Next(3) == 0 ? 1 : x).ToArray();
            var a = Reference.RandomView(random, [.. batch, m, k], r => r.Next(-9, 9));
            var b = Reference.RandomView(random, [.. other, k, n], r => r.Next(-9, 9));
            var c = a.MatMul(b);
            var full = ShapeOps.Broadcast(batch, other);
            Assert.Equal([.. full, m, n], c.Shape.ToArray());
            foreach (var index in Reference.Indices(c.Shape.ToArray()))
            {
                int sum = 0;
                for (int p = 0; p < k; p++)
                    sum += Element(a, index, index[^2], p) * Element(b, index, p, index[^1]);
                Assert.Equal(sum, c[index]);
            }
        }

        static int Element(NDArray<int> x, int[] result, int row, int column)
        {
            var batch = result[..^2];
            var index = new int[x.Rank];
            for (int axis = 0; axis < x.Rank - 2; axis++) index[axis] = x.Shape[axis] == 1 ? 0 : batch[batch.Length - (x.Rank - 2) + axis];
            index[^2] = row;
            index[^1] = column;
            return x[index];
        }
    }

    [Fact]
    public void Vectors_are_promoted_and_their_axis_dropped()
    {
        var m = NDArray<int>.From(new int[,] { { 1, 2 }, { 3, 4 } });
        var v = NDArray<int>.Vector(5, 6);
        Assert.Equal([23, 34], v.MatMul(m).ToArray());
        Assert.Equal([17, 39], m.MatMul(v).ToArray());
        Assert.Equal(61, v.MatMul(v).Item);
        Assert.Throws<ArgumentException>(() => m.MatMul(NDArray<int>.Vector(1, 2, 3)));
    }

    [Fact]
    public void Large_products_take_the_parallel_path_and_agree()
    {
        const int n = 96; // n³ is above the threshold of ArrayProducts
        var random = new Random(12);
        var a = NDArray<long>.Wrap(Enumerable.Range(0, n * n).Select(_ => (long)random.Next(-9, 9)).ToArray(), n, n);
        var b = a.Transpose().Flip(0);
        var c = a.MatMul(b);
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                long sum = 0;
                for (int k = 0; k < n; k++) sum += a[i, k] * b[k, j];
                Assert.Equal(sum, c[i, j]);
            }
    }

    [Fact]
    public void A_shared_right_matrix_keeps_the_batch_shape()
    {
        var a = NDArray<int>.Wrap(Enumerable.Range(0, 12).ToArray(), 2, 3, 2);
        var b = NDArray<int>.From(new int[,] { { 1, 0 }, { 0, 1 } });
        var c = a.MatMul(b);
        Assert.Equal([2, 3, 2], c.Shape.ToArray());
        Assert.Equal(a.ToArray(), c.ToArray());
    }
}
