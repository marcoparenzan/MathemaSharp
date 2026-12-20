// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using Xunit;

namespace MathemaSharp.LinearAlgebra.Tests;

public class ComplexLinearAlgebraTests
{
    static Complex<T>[] Random<T>(int count, int seed = 7) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        var random = new Random(seed);
        return Enumerable.Range(0, count).Select(_ => new Complex<T>(T.CreateChecked(random.NextDouble() * 4 - 2), T.CreateChecked(random.NextDouble() * 4 - 2))).ToArray();
    }

    static Complex<T>[] Product<T>(Complex<T>[] a, Complex<T>[] b, int m, int k, int n) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        var c = new Complex<T>[m * n];
        for (int i = 0; i < m; i++) for (int j = 0; j < n; j++) for (int l = 0; l < k; l++) c[i * n + j] += a[i * k + l] * b[l * n + j];
        return c;
    }

    static Complex<T>[] Adjoint<T>(Complex<T>[] a, int m, int n) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        var h = new Complex<T>[m * n];
        for (int i = 0; i < m; i++) for (int j = 0; j < n; j++) h[j * m + i] = new(a[i * n + j].Real, -a[i * n + j].Imaginary);
        return h;
    }

    static void Close<T>(Complex<T>[] expected, Complex<T>[] actual, double tolerance) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        Assert.Equal(expected.Length, actual.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.Equal(double.CreateChecked(expected[i].Real), double.CreateChecked(actual[i].Real), tolerance);
            Assert.Equal(double.CreateChecked(expected[i].Imaginary), double.CreateChecked(actual[i].Imaginary), tolerance);
        }
    }

    static Complex<double> C(double re, double im = 0) => new(re, im);

    [Fact]
    public void DeterminantKeepsTheImaginaryPart()
    {
        Assert.Equal(C(-6, 4), ComplexLinearAlgebra.Determinant<double>([C(0, 1), C(2), C(3), C(4)], 2));
        Assert.Equal(C(1), ComplexLinearAlgebra.Determinant<double>([], 0));
    }

    static void Solves<T>(double tolerance) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        const int n = 8, columns = 3;
        Complex<T>[] a = Random<T>(n * n), x = Random<T>(n * columns, 11), b = Product(a, x, n, n, columns), lu = (Complex<T>[])a.Clone();
        var pivots = new int[n];
        Assert.False(ComplexLinearAlgebra.Lu<T>(lu, n, pivots));
        ComplexLinearAlgebra.LuSolve<T>(lu, n, pivots, b, columns);
        Close(x, b, tolerance);
    }

    [Fact]
    public void LuSolvesSeveralRightHandSides() { Solves<double>(1e-12); Solves<float>(1e-3); }

    [Fact]
    public void LuReportsASingularMatrix()
    {
        // the second row is i times the first: invisible to a real factorisation of the real part
        Complex<double>[] a = [C(1, 2), C(3, -1), C(-2, 1), C(1, 3)];
        Assert.True(ComplexLinearAlgebra.Lu<double>(a, 2, new int[2]));
    }

    [Theory]
    [InlineData(5, 3)]
    [InlineData(3, 5)]
    [InlineData(4, 4)]
    public void QTimesRIsTheMatrixAndRHasARealDiagonal(int m, int n)
    {
        Complex<double>[] a = Random<double>(m * n), qr = (Complex<double>[])a.Clone(), tau = new Complex<double>[Math.Min(m, n)], r = new Complex<double>[m * n];
        ComplexLinearAlgebra.QrFactor<double>(qr, m, n, tau);
        for (int i = 0; i < m; i++) for (int j = i; j < n; j++) r[i * n + j] = qr[i * n + j];
        for (int i = 0; i < Math.Min(m, n); i++) Assert.Equal(0.0, r[i * n + i].Imaginary);
        ComplexLinearAlgebra.ApplyQ<double>(qr, m, n, tau, r, n, conjugateTranspose: false);
        Close(a, r, 1e-12);
        ComplexLinearAlgebra.ApplyQ<double>(qr, m, n, tau, r, n, conjugateTranspose: true);
        for (int i = 0; i < m; i++) for (int j = 0; j < Math.Min(i, n); j++) Assert.Equal(0.0, Complex<double>.Abs(r[i * n + j]), 1e-12);
    }

    [Fact]
    public void LeastSquaresLeavesAResidualOrthogonalToTheColumns()
    {
        Complex<double>[] a = Random<double>(6 * 3), b = Random<double>(6, 3);
        var x = ComplexLinearAlgebra.LeastSquares<double>(a, 6, 3, b, 1);
        var residual = b.Zip(Product(a, x, 6, 3, 1), (p, q) => p - q).ToArray();
        Close(new Complex<double>[3], Product(Adjoint(a, 6, 3), residual, 3, 6, 1), 1e-12);
    }

    [Fact]
    public void AnUnderdeterminedSystemGetsTheSolutionOfLeastNorm()
    {
        Complex<double>[] a = Random<double>(2 * 4), b = Random<double>(2, 3);
        var x = ComplexLinearAlgebra.LeastSquares<double>(a, 2, 4, b, 1);
        Close(b, Product(a, x, 2, 4, 1), 1e-12);
        // the solution of least norm is in the row space: x = aᴴ·(a·aᴴ)⁻¹·b
        var h = Adjoint(a, 2, 4);
        var gram = Product(a, h, 2, 4, 2);
        var pivots = new int[2];
        ComplexLinearAlgebra.Lu<double>(gram, 2, pivots);
        var y = (Complex<double>[])b.Clone();
        ComplexLinearAlgebra.LuSolve<double>(gram, 2, pivots, y, 1);
        Close(Product(h, y, 4, 2, 1), x, 1e-12);
    }

    [Fact]
    public void SvdRebuildsTheMatrixWithOrthonormalFactors()
    {
        const int m = 6, n = 4;
        var a = Random<double>(m * n);
        var (u, s, v) = ComplexLinearAlgebra.ThinSvd<double>(a, m, n);
        var us = u.Select((z, i) => new Complex<double>(z.Real * s[i % n], z.Imaginary * s[i % n])).ToArray();
        Close(a, Product(us, Adjoint(v, n, n), m, n, n), 1e-12);
        var identity = new Complex<double>[n * n];
        for (int i = 0; i < n; i++) identity[i * n + i] = Complex<double>.One;
        Close(identity, Product(Adjoint(u, m, n), u, n, m, n), 1e-12);
        Close(identity, Product(Adjoint(v, n, n), v, n, n, n), 1e-12);
        Assert.Equal(s.OrderByDescending(x => x), s);
    }

    [Fact]
    public void SingularValuesShowTheComplexRank()
    {
        // [i 1; 1 -i] has rank 1; its real part alone has rank 2
        var (_, s, _) = ComplexLinearAlgebra.ThinSvd<double>([C(0, 1), C(1), C(1), C(0, -1)], 2, 2);
        Assert.Equal(2.0, s[0], 1e-14);
        Assert.Equal(0.0, s[1], 1e-14);
    }
}
