using System.Globalization;
using System.Numerics;
using MathemaSharp.Arrays;

namespace MathemaSharp.Arrays.Tests;

/// <summary>Complex products and quotients against values frozen from NumPy (complex-numpy.txt), including signed zeros,
/// infinities, NaN and magnitudes that overflow or underflow.</summary>
public class ComplexTests
{
    [Fact]
    public void Complex128_has_the_bits_of_numpy() => Check("complex128",
        s => BitConverter.Int64BitsToDouble(long.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture)),
        x => double.IsNaN(x) ? -1 : BitConverter.DoubleToInt64Bits(x));

    [Fact]
    public void Complex64_has_the_bits_of_numpy() => Check("complex64",
        s => BitConverter.Int32BitsToSingle(int.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture)),
        x => float.IsNaN(x) ? -1 : BitConverter.SingleToInt32Bits(x));

    static void Check<T>(string type, Func<string, T> parse, Func<T, long> bits) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        var rows = File.ReadLines(Path.Combine(AppContext.BaseDirectory, "complex-numpy.txt"))
            .Where(line => line.StartsWith(type + " ")).Select(line => line.Split(' ')[1..].Select(parse).ToArray()).ToArray();
        Assert.Equal(600, rows.Length);
        NDArray<Complex<T>> Column(int at) => NDArray<Complex<T>>.From(rows.Select(r => new Complex<T>(r[at], r[at + 1])).ToArray(), rows.Length);
        var a = Column(0);
        var b = Column(2);
        var failures = new List<string>();
        var product = Elementwise.Apply<Complex<T>, Complex<T>, Complex<T>, FusedComplexMultiplyOperator<T>>(a, b);
        var quotient = Elementwise.Apply<Complex<T>, Complex<T>, Complex<T>, FusedComplexDivideOperator<T>>(a, b);
        foreach (var (name, expected, actual) in new[] { ("*", Column(4), product), ("/", Column(6), quotient) })
            for (int i = 0; i < rows.Length; i++)
            {
                Complex<T> e = expected[i], x = actual[i];
                if (bits(e.Real) != bits(x.Real) || bits(e.Imaginary) != bits(x.Imaginary))
                    failures.Add($"row {i}: ({a[i].Real}, {a[i].Imaginary}) {name} ({b[i].Real}, {b[i].Imaginary}) NumPy ({e.Real}, {e.Imaginary}) got ({x.Real}, {x.Imaginary})");
            }
        Assert.True(failures.Count == 0, $"{failures.Count} differences:\n" + string.Join("\n", failures.Take(15)));
    }
}
