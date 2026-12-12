// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using Xunit;

namespace MathemaSharp.Kernels.Tests;

/// <summary>The products that add into their result, against the plain product with the transpose written out.</summary>
public class AccumulatingProductTests
{
    static float[] Values(Random random, int n) => Enumerable.Range(0, n).Select(_ => (float)(random.NextDouble() * 4 - 2)).ToArray();

    static float[] Transpose(float[] a, int rows, int columns)
    {
        var t = new float[a.Length];
        for (int i = 0; i < rows; i++)
            for (int j = 0; j < columns; j++) t[j * rows + i] = a[i * columns + j];
        return t;
    }

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(3, 5, 4)]
    [InlineData(17, 33, 19)]
    public void IntoZeroTheBitsAreThoseOfTheProductWithTheTranspose(int m, int n, int k)
    {
        var random = new Random(1);
        float[] a = Values(random, m * n), b = Values(random, k * n), expected = new float[m * k], actual = new float[m * k];
        Products.MatMul<float>(a, Transpose(b, k, n), expected, m, n, k);
        Products.AddMatMulTransposedRight<float>(a, b, actual, m, n, k);
        Assert.Equal(expected, actual);

        float[] x = Values(random, m * k), y = Values(random, m * n), left = new float[k * n], added = new float[k * n];
        Products.MatMul<float>(Transpose(x, m, k), y, left, k, m, n);
        Products.AddMatMulTransposedLeft<float>(x, y, added, m, k, n);
        Assert.Equal(left, added);
    }

    [Fact]
    public void TheyAddToWhatIsThere()
    {
        double[] c = [10, 20];
        Products.AddMatMulTransposedRight<double>([1, 2], [3, 4, 5, 6], c, 1, 2, 2);   // [1 2] times the transpose of [[3 4] [5 6]]
        Assert.Equal([21.0, 37.0], c);
        Products.AddMatMulTransposedLeft<double>([1, 2], [3], c, 1, 2, 1);             // the column [1 2] times [3]
        Assert.Equal([24.0, 43.0], c);
    }

    [Fact]
    public void TooShortBuffersAreRefused()
        => Assert.Throws<ArgumentException>(() => Products.AddMatMulTransposedRight<double>([1], [1, 2], new double[1], 1, 2, 1));
}
