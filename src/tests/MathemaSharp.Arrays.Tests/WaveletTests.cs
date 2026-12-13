using MathemaSharp.Arrays;
using MathemaSharp.Kernels;

namespace MathemaSharp.Arrays.Tests;

/// <summary>The wavelet transform along an axis: every line is transformed as alone, and the inverse rebuilds the signal.</summary>
public class WaveletTests
{
    static WaveletFilterBank Bank(string name) => WaveletFilterBank.TryGet(name, out var bank) ? bank : throw new ArgumentException(name);

    static NDArray<float> Signal => NDArray<float>.From(Enumerable.Range(0, 48).Select(i => MathF.Sin(i * 0.7f) * 5).ToArray(), 6, 8);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Each_line_is_transformed_alone(int axis)
    {
        var a = Signal;
        var (approximation, detail) = a.Dwt(Bank("db2"), axis: axis);
        var lines = axis == 1 ? a : a.Transpose();
        var low = axis == 1 ? approximation : approximation.Transpose();
        var high = axis == 1 ? detail : detail.Transpose();
        for (int line = 0; line < lines.Shape[0]; line++)
        {
            var (expectedLow, expectedHigh) = WaveletTransform.Dwt<float>(lines.View(line, Selector.All).ToArray(), Bank("db2"));
            Assert.Equal(expectedLow, low.View(line, Selector.All).ToArray());
            Assert.Equal(expectedHigh, high.View(line, Selector.All).ToArray());
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void The_inverse_rebuilds_the_signal(int axis)
    {
        var (approximation, detail) = Signal.Dwt(Bank("db2"), axis: axis);
        var rebuilt = ArrayWavelets.Idwt(approximation, detail, Bank("db2"), axis: axis);
        Assert.Equal([6, 8], rebuilt.Shape.ToArray());
        var expected = Signal.ToArray();
        var actual = rebuilt.ToArray();
        for (int i = 0; i < expected.Length; i++) Assert.Equal(expected[i], actual[i], 1e-5f);
    }
}
