using System.Numerics;
using MathemaSharp.Kernels;

namespace MathemaSharp.Kernels.Tests;

public class GenericTransformTests
{
    static void AgreesWithTheDefinition<T>(double tolerance) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        var random = new Random(4);
        foreach (int n in new[] { 1, 2, 3, 8, 12, 17, 64 })
        {
            var x = Enumerable.Range(0, n).Select(_ => new Complex<T>(T.CreateChecked(random.NextDouble() - 0.5), T.CreateChecked(random.NextDouble() - 0.5))).ToArray();
            var y = (Complex<T>[])x.Clone();
            Fourier.Transform<T>(y, false);
            for (int k = 0; k < n; k++)
            {
                T re = T.Zero, im = T.Zero;
                for (int j = 0; j < n; j++)
                {
                    var w = Fourier.Twiddle<T>((long)j * k % n, n); // cos, sin of the positive angle; the transform uses the negative one
                    re += x[j].Real * w.Real + x[j].Imaginary * w.Imaginary;
                    im += x[j].Imaginary * w.Real - x[j].Real * w.Imaginary;
                }
                Assert.InRange(double.CreateChecked(T.Abs(y[k].Real - re)), 0, tolerance);
                Assert.InRange(double.CreateChecked(T.Abs(y[k].Imaginary - im)), 0, tolerance);
            }
            Fourier.Transform<T>(y, true);
            T scale = Fourier.Scale<T>(FourierNorm.Backward, n, true);
            for (int k = 0; k < n; k++) Assert.InRange(double.CreateChecked(T.Abs(y[k].Real * scale - x[k].Real)), 0, tolerance);
        }
    }

    [Fact] public void Fourier_in_float() => AgreesWithTheDefinition<float>(1e-4);
    [Fact] public void Fourier_in_double() => AgreesWithTheDefinition<double>(1e-12);
    [Fact] public void Fourier_in_decimal128() => AgreesWithTheDefinition<Decimal128>(1e-28);

    [Fact]
    public void Real_inverse_and_frequencies_in_float()
    {
        var x = new Complex<float>[] { new(10, 0), new(-2, 2), new(-2, 0) };
        var signal = new float[4];
        Fourier.InverseReal<float>(x, signal, 0.25f);
        Assert.Equal([1f, 2f, 3f, 4f], signal);
        var f = new float[4];
        Fourier.Frequencies(f.AsSpan(), 0.5f);
        Assert.Equal([0f, 0.5f, -1f, -0.5f], f);
    }

    [Fact]
    public void Quantile_positions_follow_their_own_type()
    {
        Decimal128[] x = [(Decimal128)1, (Decimal128)2, (Decimal128)3, (Decimal128)4];
        var result = new Decimal128[1];
        Statistics.Quantile<Decimal128, Decimal128>(x, new Lane(4, 1, 1), [(Decimal128)1 / (Decimal128)3], result, QuantileMethod.Linear);
        Assert.InRange(double.CreateChecked(result[0]), 2 - 1e-15, 2 + 1e-15);
    }

    [Fact]
    public void Compensated_sum_is_neumaiers()
    {
        var random = new Random(5);
        for (int trial = 0; trial < 2000; trial++)
        {
            var x = Enumerable.Range(0, random.Next(1, 20)).Select(_ => (random.Next(2) == 0 ? -1 : 1) * Math.Pow(10, random.Next(-3, 17)) * random.Next(1, 4)).ToArray();
            double s = 0, c = 0;
            foreach (double v in x)
            {
                double t = s + v;
                c += Math.Abs(s) >= Math.Abs(v) ? (s - t) + v : (v - t) + s;
                s = t;
            }
            var result = new double[1];
            Reductions.Sum<double>(x, new Lane(x.Length, 1, 1), result, method: SumMethod.Compensated);
            Assert.Equal(BitConverter.DoubleToInt64Bits(s + c), BitConverter.DoubleToInt64Bits(result[0]));
        }
    }
}
