// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using Xunit;

namespace MathemaSharp.Arrays.Tests;

public class CombineTests
{
    [Fact]
    public void ADelegateIsBroadcastLikeAnOperator()
    {
        var row = NDArray<int>.Vector(1, 2, 3);
        var column = NDArray<int>.From([10, 20], 2, 1);
        var sums = column.Combine(row, (a, b) => a + b);
        Assert.Equal([2, 3], sums.Shape.ToArray());
        Assert.Equal([11, 12, 13, 21, 22, 23], sums.ToArray());
    }

    [Fact]
    public void TheShapesMustAgree() =>
        Assert.ThrowsAny<ArgumentException>(() => NDArray<int>.Vector(1, 2).Combine(NDArray<int>.Vector(1, 2, 3), (a, b) => a + b));
}
