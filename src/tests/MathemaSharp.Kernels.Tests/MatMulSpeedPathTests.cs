// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using MathemaSharp.Kernels;
using Xunit;

namespace MathemaSharp.Kernels.Tests;

/// <summary>The vectorised and the parallel products give the bits of the plain triple loop.</summary>
public class MatMulSpeedPathTests
{
    [Fact] public void Single() => SameBits<float>();
    [Fact] public void Double() => SameBits<double>();

    static void SameBits<T>() where T : IFloatingPointIeee754<T>
    {
        var random = new Random(1);
        foreach (var (m, k, n) in new[] { (1, 1, 1), (3, 5, 7), (4, 9, 16), (13, 11, 37), (40, 30, 65) })
        {
            // sizes around the vector width, very different magnitudes, a few special values
            T[] Values(int count) => Enumerable.Range(0, count).Select(i => (i % 97) switch
            {
                41 => -T.Zero, 53 => T.PositiveInfinity, 67 => T.NaN, 79 => T.Epsilon,
                _ => T.CreateChecked((random.NextDouble() - 0.5) * Math.Pow(10, random.Next(-6, 7))),
            }).ToArray();
            T[] a = Values(m * k), b = Values(k * n), expected = new T[m * n], actual = new T[m * n], parallel = new T[m * n];
            for (int i = 0; i < m; i++)
                for (int j = 0; j < n; j++)
                {
                    T s = T.Zero;
                    for (int p = 0; p < k; p++) s += a[i * k + p] * b[p * n + j];
                    expected[i * n + j] = s;
                }
            Products.MatMul<T>(a, b, actual, m, k, n);
            Products.MatMulParallel(a, b, parallel, m, k, n);
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.True(Same(expected[i], actual[i]), $"{m}x{k}x{n}[{i}]: {actual[i]} vs {expected[i]}");
                Assert.True(Same(expected[i], parallel[i]), $"parallel {m}x{k}x{n}[{i}]: {parallel[i]} vs {expected[i]}");
            }
        }

        static bool Same(T x, T y) => T.IsNaN(x) ? T.IsNaN(y) : x == y && T.IsNegative(x) == T.IsNegative(y);
    }
}
