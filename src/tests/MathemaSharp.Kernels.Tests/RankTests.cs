// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using Xunit;

namespace MathemaSharp.Kernels.Tests;

public class RankTests
{
    // the values 20, 10, 20, 30 in ascending order are at positions 1, 0, 2, 3
    static (float[] Ranks, int Groups) Rank(RankMethod method)
    {
        var ranks = new float[4];
        int groups = Statistics.Rank<float>([1, 0, 2, 3], [true, true, false, true], ranks, method);
        return (ranks, groups);
    }

    [Theory]
    [InlineData(RankMethod.Average, 2.5f, 1f, 2.5f, 4f)]
    [InlineData(RankMethod.Min, 2f, 1f, 2f, 4f)]
    [InlineData(RankMethod.Max, 3f, 1f, 3f, 4f)]
    [InlineData(RankMethod.First, 2f, 1f, 3f, 4f)]
    [InlineData(RankMethod.Dense, 2f, 1f, 2f, 3f)]
    public void TiesShareARankByTheMethod(RankMethod method, float a, float b, float c, float d)
    {
        var (ranks, groups) = Rank(method);
        Assert.Equal([a, b, c, d], ranks);
        Assert.Equal(3, groups);
    }
}
