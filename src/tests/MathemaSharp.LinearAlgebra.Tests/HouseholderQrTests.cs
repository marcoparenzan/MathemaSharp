// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using Xunit;

namespace MathemaSharp.LinearAlgebra.Tests;

public class HouseholderQrTests
{
    static void Reconstructs<T>(int m, int n, double tolerance) where T : IFloatingPointIeee754<T>
    {
        var random = new Random(5);
        var a = Enumerable.Range(0, m * n).Select(_ => T.CreateChecked(random.NextDouble() * 4 - 2)).ToArray();
        var qr = (T[])a.Clone();
        var tau = new T[Math.Min(m, n)];
        HouseholderQr.Factor<T>(qr, m, n, tau);
        var product = new T[m * n];
        for (int i = 0; i < m; i++)
            for (int j = i; j < n; j++) product[i * n + j] = qr[i * n + j];
        HouseholderQr.ApplyQ<T>(qr, m, n, tau, product, n, transpose: false);
        for (int i = 0; i < a.Length; i++) Assert.Equal(double.CreateChecked(a[i]), double.CreateChecked(product[i]), tolerance);
    }

    [Theory]
    [InlineData(5, 3)]
    [InlineData(3, 5)]
    [InlineData(4, 4)]
    public void QTimesRIsTheMatrix(int m, int n)
    {
        Reconstructs<double>(m, n, 1e-12);
        Reconstructs<float>(m, n, 1e-5);
    }

    [Fact]
    public void NothingBelowTheDiagonalKeepsTheSign()
    {
        double[] a = [-3, 0, 0, 2], tau = new double[2];
        HouseholderQr.Factor<double>(a, 2, 2, tau);
        Assert.Equal([-3.0, 0, 0, 2], a);
        Assert.Equal([0.0, 0], tau);
    }

    [Fact]
    public void LeastSquaresLeavesAResidualOrthogonalToTheColumns()
    {
        double[] a = [1, 1, 1, 2, 1, 3, 1, 4], b = [2, 3, 5, 4];
        var x = HouseholderQr.Solve<double>(a, 4, 2, b, 1);
        for (int j = 0; j < 2; j++)
            Assert.Equal(0.0, Enumerable.Range(0, 4).Sum(i => a[i * 2 + j] * (b[i] - a[i * 2] * x[0] - a[i * 2 + 1] * x[1])), 12);
    }

    [Fact]
    public void AnUnderdeterminedSystemGivesTheShortestSolution()
    {
        var x = HouseholderQr.Solve<double>([1.0, 1.0], 1, 2, [2.0], 1);
        Assert.Equal(1.0, x[0], 12);
        Assert.Equal(1.0, x[1], 12);
    }
}
