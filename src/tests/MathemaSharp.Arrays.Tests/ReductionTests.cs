using System.Numerics;
using MathemaSharp.Arrays;
using MathemaSharp.Kernels;

namespace MathemaSharp.Arrays.Tests;

public class ReductionTests
{
    // The elements of each lane, in the row-major order of the kept and then of the reduced axes.
    static List<List<T>> Lanes<T>(NDArray<T> a, int[] axes)
    {
        var lanes = new Dictionary<string, List<T>>();
        var kept = Enumerable.Range(0, a.Rank).Except(axes).ToArray();
        foreach (var index in Reference.Indices(kept.Select(i => a.Shape[i]).ToArray())) lanes.Add(string.Join(",", index), []);
        foreach (var index in Reference.Indices(a.Shape.ToArray())) lanes[string.Join(",", kept.Select(i => index[i]))].Add(a[index]);
        return [.. lanes.Values];
    }

    [Fact]
    public void Reductions_over_any_axes_of_any_layout()
    {
        var random = new Random(8);
        for (int trial = 0; trial < 2000; trial++)
        {
            var a = Reference.RandomView(random, Reference.RandomShape(random), r => r.Next(-50, 50));
            var axes = Enumerable.Range(0, a.Rank).Where(_ => random.Next(2) == 0).ToArray();
            var lanes = Lanes(a, axes);
            Assert.Equal(lanes.Select(l => l.Sum()), a.Sum(axes).ToArray());
            Assert.Equal(lanes.Select(l => l.Aggregate(1, (p, x) => unchecked(p * x))), a.Product(axes).ToArray());
            if (lanes.All(l => l.Count > 0))
            {
                Assert.Equal(lanes.Select(l => l.Max()), a.Max(axes).ToArray());
                Assert.Equal(lanes.Select(l => l.Min()), a.Min(axes).ToArray());
            }
            var doubles = a.ConvertChecked<int, double>();
            if (lanes.All(l => l.Count > 0))
            {
                var means = lanes.Select(l => l.Average()).ToArray();
                Assert.Equal(means, doubles.Mean(axes).ToArray());
                var variances = lanes.Select((l, i) => l.Sum(x => (x - means[i]) * (x - means[i])) / l.Count).ToArray();
                var computed = doubles.Variance(axes).ToArray();
                for (int i = 0; i < variances.Length; i++) Assert.Equal(variances[i], computed[i], 1e-9);
            }
        }
    }

    [Fact]
    public void Shapes_follow_keepdims()
    {
        var a = NDArray<int>.Zeros(2, 3, 4);
        Assert.Equal([2, 4], a.Sum([1]).Shape.ToArray());
        Assert.Equal([2, 1, 4], a.Sum([1], keepDims: true).Shape.ToArray());
        Assert.Equal(0, a.Sum().Rank);
        Assert.Equal([3], a.Sum([0, -1]).Shape.ToArray());
        Assert.Throws<ArgumentException>(() => a.Sum([0, 0]));
        Assert.Throws<ArgumentException>(() => NDArray<int>.Zeros(0).Max());
        Assert.Equal(0, NDArray<int>.Zeros(0).Sum().Item);
    }

    [Fact]
    public void Complex_and_decimal_sums()
    {
        var z = NDArray<Complex>.Vector(new(1, 2), new(3, -5));
        Assert.Equal(new Complex(4, -3), z.Sum().Item);
        Assert.Equal(new Complex(13, 1), z.Product().Item);
        var d = NDArray<Decimal128>.Wrap(Enumerable.Repeat((Decimal128)1 / (Decimal128)10, 1000).ToArray(), 1000);
        Assert.Equal((Decimal128)100, d.Sum(method: SumMethod.Sequential).Item);
    }

    [Fact]
    public void Nan_propagates_unless_omitted()
    {
        var a = NDArray<double>.Vector(1, double.NaN, 3);
        Assert.True(double.IsNaN(a.Sum().Item));
        Assert.True(double.IsNaN(a.Max().Item));
        Assert.Equal(4, a.Sum(nan: NanPolicy.Omit).Item);
        Assert.Equal(3, a.Max(nan: NanPolicy.Omit).Item);
    }

    [Fact]
    public void Running_totals_follow_the_axis()
    {
        var a = NDArray<int>.From(new int[,] { { 1, 2 }, { 3, 4 } });
        Assert.Equal([1, 2, 4, 6], a.CumulativeSum(0).ToArray());
        Assert.Equal([1, 3, 3, 7], a.CumulativeSum(1).ToArray());
        Assert.Equal([1, 3, 2, 8], a.Transpose().CumulativeProduct(1).ToArray());
    }

    static void SumsAndProducts<T>(Func<Random, T> element) where T : INumberBase<T>
    {
        var random = new Random(11);
        for (int trial = 0; trial < 300; trial++)
        {
            var a = Reference.RandomView(random, Reference.RandomShape(random), element);
            var axes = Enumerable.Range(0, a.Rank).Where(_ => random.Next(2) == 0).ToArray();
            var lanes = Lanes(a, axes);
            Assert.Equal(lanes.Select(l => l.Aggregate(T.Zero, (s, x) => s + x)), a.Sum(axes, method: SumMethod.Sequential).ToArray());
            Assert.Equal(lanes.Select(l => l.Aggregate(T.One, (p, x) => p * x)), a.Product(axes).ToArray());
        }
    }

    // Small integers are exact in every type here, so the order of accumulation cannot show.
    [Fact] public void Sums_float() => SumsAndProducts(r => (float)r.Next(-3, 4));
    [Fact] public void Sums_long() => SumsAndProducts(r => (long)r.Next(-3, 4));
    [Fact] public void Sums_decimal128() => SumsAndProducts(r => (Decimal128)r.Next(-3, 4));
    [Fact] public void Sums_complex() => SumsAndProducts(r => new Complex(r.Next(-3, 4), r.Next(-3, 4)));

    [Fact]
    public void SumTo_undoes_broadcasting()
    {
        var random = new Random(13);
        for (int trial = 0; trial < 1000; trial++)
        {
            var shape = Reference.RandomShape(random);
            var small = Reference.Partner(random, shape);
            var a = Reference.RandomView(random, shape, r => r.Next(-9, 9));
            var expected = NDArray<int>.Zeros(small);
            foreach (var index in Reference.Indices(shape))
            {
                var own = small.Select((n, i) => n == 1 ? 0 : index[index.Length - small.Length + i]).ToArray();
                expected[own] += a[index];
            }
            var sum = a.SumTo(small);
            Assert.Equal(small, sum.Shape.ToArray());
            Assert.Equal(expected.ToArray(), sum.ToArray());
        }
        Assert.Throws<ArgumentException>(() => NDArray<int>.Zeros(2, 3).SumTo([2]));
    }
}
