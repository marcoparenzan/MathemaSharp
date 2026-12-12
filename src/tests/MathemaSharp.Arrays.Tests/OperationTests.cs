using System.Numerics;
using MathemaSharp.Arrays;

namespace MathemaSharp.Arrays.Tests;

public class OperationTests
{
    static void Arithmetic<T>(Func<Random, T> element, int seed) where T : INumberBase<T>
    {
        var random = new Random(seed);
        for (int trial = 0; trial < 500; trial++)
        {
            var shape = Reference.RandomShape(random);
            var a = Reference.RandomView(random, shape, element);
            var b = Reference.RandomView(random, Reference.Partner(random, shape), element);
            var sum = a + b;
            var product = b * a;
            var negated = -a;
            var full = ShapeOps.Broadcast(a.Shape, b.Shape);
            Assert.Equal(Reference.Indices(full).Select(i => Reference.Broadcast(a, i) + Reference.Broadcast(b, i)), sum.ToArray());
            Assert.Equal(Reference.Indices(full).Select(i => Reference.Broadcast(b, i) * Reference.Broadcast(a, i)), product.ToArray());
            Assert.Equal(Reference.Values(a).Select(x => -x), negated.ToArray());
        }
    }

    [Fact] public void Arithmetic_double() => Arithmetic(r => r.NextDouble() - 0.5, 2);
    [Fact] public void Arithmetic_float() => Arithmetic(r => r.NextSingle() - 0.5f, 3);
    [Fact] public void Arithmetic_int_wraps() => Arithmetic(r => r.Next(int.MinValue, int.MaxValue), 4);
    [Fact] public void Arithmetic_long() => Arithmetic(r => r.NextInt64(), 5);
    [Fact] public void Arithmetic_decimal128() => Arithmetic(r => (Decimal128)r.Next(-1000, 1000) / (Decimal128)8, 6);
    [Fact] public void Arithmetic_complex() => Arithmetic(r => new Complex(r.Next(-9, 9), r.Next(-9, 9)), 7);

    [Fact]
    public void Containers_and_maps_accept_types_that_are_not_numbers()
    {
        var flags = NDArray<bool>.From([true, false, true, true], 2, 2);
        Assert.Equal([true, true, false, true], flags.Transpose().ToArray());
        Assert.Equal([false, true, false, false], flags.Map(x => !x).ToArray());
        var dates = NDArray<DateOnly>.Vector(new DateOnly(2026, 12, 12));
        Assert.Equal(12, dates.Map(d => d.Day)[0]);
    }

    [Fact]
    public void Update_changes_the_target_in_place()
    {
        var target = NDArray<int>.Wrap([1, 2, 3, 4], 2, 2);
        var buffer = target.Buffer;
        Elementwise.Update<int, int, AddOperator<int>>(target, NDArray<int>.Vector(10, 20));
        Assert.Equal([11, 22, 13, 24], buffer);
        Elementwise.Update<int, int, AddOperator<int>>(target, target.Transpose()); // same buffer, another layout
        Assert.Equal([22, 35, 35, 48], buffer);
    }

    [Fact]
    public void Functions_use_the_generic_math_of_the_type()
    {
        var x = NDArray<Decimal128>.Vector((Decimal128)4, (Decimal128)9);
        Assert.Equal([(Decimal128)2, (Decimal128)3], x.Sqrt().ToArray());
        var y = NDArray<float>.Vector(0f, float.NaN);
        Assert.True(float.IsNaN(y.Maximum(NDArray<float>.Vector(1f, 1f))[1]));
        Assert.Throws<OverflowException>(() => NDArray<int>.Vector(300).ConvertChecked<int, byte>());
    }

    static void Differences<T>(Func<Random, T> element, T scalar) where T : INumberBase<T>
    {
        var random = new Random(10);
        for (int trial = 0; trial < 300; trial++)
        {
            var shape = Reference.RandomShape(random);
            var a = Reference.RandomView(random, shape, element);
            var b = Reference.RandomView(random, Reference.Partner(random, shape), element);
            var full = ShapeOps.Broadcast(a.Shape, b.Shape);
            Assert.Equal(Reference.Indices(full).Select(i => Reference.Broadcast(a, i) - Reference.Broadcast(b, i)), (a - b).ToArray());
            Assert.Equal(Reference.Indices(full).Select(i => Reference.Broadcast(a, i) / Reference.Broadcast(b, i)), (a / b).ToArray());
            var values = Reference.Values(a);
            Assert.Equal(values.Select(x => x + scalar), (a + scalar).ToArray());
            Assert.Equal(values.Select(x => scalar - x), (scalar - a).ToArray());
            Assert.Equal(values.Select(x => x * scalar), (a * scalar).ToArray());
            Assert.Equal(values.Select(x => x / scalar), (a / scalar).ToArray());
        }
    }

    [Fact] public void Differences_double() => Differences(r => r.NextDouble() - 0.5, 3.0);
    [Fact] public void Differences_long_divides_as_csharp_does() => Differences(r => (long)r.Next(1, 1000), 7L);
    [Fact] public void Differences_decimal128() => Differences(r => (Decimal128)r.Next(1, 100), (Decimal128)4);
}
