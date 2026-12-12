using System.Numerics;
using MathemaSharp.Arrays;

namespace MathemaSharp.Arrays.Tests;

/// <summary>The naive side of the property tests: everything is read element by element through the indexer.</summary>
static class Reference
{
    public static IEnumerable<int[]> Indices(int[] shape)
    {
        if (shape.Any(n => n == 0)) yield break;
        var index = new int[shape.Length];
        while (true)
        {
            yield return (int[])index.Clone();
            int axis = shape.Length - 1;
            while (axis >= 0 && ++index[axis] == shape[axis]) index[axis--] = 0;
            if (axis < 0) yield break;
        }
    }

    public static T[] Values<T>(NDArray<T> a) => Indices(a.Shape.ToArray()).Select(i => a[i]).ToArray();

    /// <summary>The element of <paramref name="a"/> that broadcasting puts at <paramref name="index"/> of the larger shape.</summary>
    public static T Broadcast<T>(NDArray<T> a, int[] index)
    {
        var own = new int[a.Rank];
        for (int axis = 0; axis < a.Rank; axis++) own[axis] = a.Shape[axis] == 1 ? 0 : index[index.Length - a.Rank + axis];
        return a[own];
    }

    /// <summary>A random view of a random buffer: offset, permuted axes, reversed and stepped slices.</summary>
    public static NDArray<T> RandomView<T>(Random random, int[] shape, Func<Random, T> element)
    {
        var steps = shape.Select(_ => random.Next(1, 3)).ToArray();
        var backing = shape.Select((n, i) => n * steps[i] + random.Next(0, 3)).ToArray();
        var order = Enumerable.Range(0, shape.Length).OrderBy(_ => random.Next()).ToArray();
        var inverse = new int[order.Length];
        for (int i = 0; i < order.Length; i++) inverse[order[i]] = i;
        var storedShape = order.Select(i => backing[i]).ToArray();
        var values = Enumerable.Range(0, ShapeOps.SizeOf(storedShape)).Select(_ => element(random)).ToArray();
        var view = NDArray<T>.Wrap(values, storedShape).Transpose(inverse);
        var selectors = shape.Select((n, i) =>
        {
            int spare = backing[i] - n * steps[i];
            int start = n == 0 ? 0 : random.Next(0, spare + 1);
            bool backwards = n > 0 && random.Next(2) == 0;
            int last = start + (n - 1) * steps[i];
            return n == 0 ? Selector.Slice(0, 0)
                : backwards ? Selector.Slice(last, start - 1 < 0 ? null : start - 1, -steps[i])
                : Selector.Slice(start, last + 1, steps[i]);
        }).ToArray();
        return view.View(selectors);
    }

    public static int[] RandomShape(Random random, int maxRank = 4) => Enumerable.Range(0, random.Next(0, maxRank + 1))
        .Select(_ => random.Next(0, 10) == 0 ? 0 : random.Next(1, 5)).ToArray();

    /// <summary>A shape that broadcasts with <paramref name="shape"/>.</summary>
    public static int[] Partner(Random random, int[] shape)
    {
        int drop = random.Next(0, shape.Length + 1);
        return shape.Skip(drop).Select(n => random.Next(3) == 0 ? 1 : n).ToArray();
    }
}
