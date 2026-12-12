// Baseline of the arrays work (ARRAYS-PLAN.md): result fingerprints and timings, to compare before and after.
// Run from the repository root:  dotnet run -c Release ops/ArraysBaseline.cs -- <output folder>
// Fingerprints must not change unless the diary (ARRAYS-LOG.md) says why. Timings are medians of a Stopwatch, not a
// BenchmarkDotNet run: they show changes of tens of percent, not of a few.
#:property TargetFramework=net11.0
#:property PublishAot=false
#:package System.Numerics.Tensors@11.0.0
#:project ../../NDSharp/src/NDSharp/NDSharp.csproj
#:project ../src/libs/MathemaSharp.Neural/MathemaSharp.Neural.csproj
using System.Diagnostics;
using System.Numerics;
using TensorPrimitives = System.Numerics.Tensors.TensorPrimitives; // only this type is needed from the namespace
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using MathemaSharp.Neural;
using NDSharp;

var output = args.Length > 0 ? args[0] : @"D:\Dev\BuildArtifacts\MathemaSharp\arrays-baseline";
Directory.CreateDirectory(output);
var prints = new List<string>();
var times = new List<string> { $".NET {Environment.Version}, {Environment.ProcessorCount} logical processors, median of 15 runs" };

// Own generator, so the inputs do not depend on any code under test.
ulong state = 0x9E3779B97F4A7C15;
double Next() { state ^= state << 13; state ^= state >> 7; state ^= state << 17; return (state >> 11) * (1.0 / (1UL << 53)) * 4 - 2; }
double[] Values(int n) => Enumerable.Range(0, n).Select(_ => Next()).ToArray();

string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexString(SHA256.HashData(bytes))[..16];
string HashOf(NDArray a)
{
    var c = a.Copy();
    var bytes = c.Buffer switch
    {
        bool[] v => MemoryMarshal.AsBytes<bool>(v).ToArray(),
        sbyte[] v => MemoryMarshal.AsBytes<sbyte>(v).ToArray(),
        byte[] v => v,
        short[] v => MemoryMarshal.AsBytes<short>(v).ToArray(),
        int[] v => MemoryMarshal.AsBytes<int>(v).ToArray(),
        long[] v => MemoryMarshal.AsBytes<long>(v).ToArray(),
        Half[] v => MemoryMarshal.AsBytes<Half>(v).ToArray(),
        float[] v => MemoryMarshal.AsBytes<float>(v).ToArray(),
        double[] v => MemoryMarshal.AsBytes<double>(v).ToArray(),
        Complex[] v => MemoryMarshal.AsBytes<Complex>(v).ToArray(),
        var other => throw new NotSupportedException(other.GetType().Name),
    };
    return $"{a.DType} [{string.Join(",", a.Shape)}] {Hash(bytes)}";
}
void Print(string name, Func<NDArray> f)
{
    try { prints.Add($"{name}: {HashOf(f())}"); }
    catch (Exception e) { prints.Add($"{name}: {e.GetType().Name}"); }
}

// ---------------------------------------------------------------- fingerprints of NDSharp
var x = NDArray.FromArray(Values(24 * 16), 24, 16);
var y = NDArray.FromArray(Values(24 * 16), 24, 16);
var row = NDArray.FromArray(Values(16), 16);
var square = NDArray.FromArray(Values(16 * 16), 16, 16);
var z = NDArray.FromArray(Enumerable.Range(0, 384).Select(_ => new Complex(Next(), Next())).ToArray(), 24, 16);
var w = NDArray.FromArray(Enumerable.Range(0, 384).Select(_ => new Complex(Next(), Next())).ToArray(), 24, 16);

foreach (var type in new[] { DType.Float64, DType.Float32, DType.Float16, DType.Int32, DType.UInt8, DType.Complex128, DType.Complex64 })
{
    var complex = type is DType.Complex128 or DType.Complex64;
    var a = (complex ? z : x).AsType(type);
    var b = (complex ? w : y).AsType(type);
    var reversed = a.Get(new Slice(null, null, -1), new Slice(null, null, 2));
    Print($"{type} add", () => np.Add(a, b));
    Print($"{type} multiply", () => np.Multiply(a, b));
    Print($"{type} divide", () => np.Divide(a, b));
    Print($"{type} broadcast", () => np.Multiply(a, row.AsType(type == DType.UInt8 ? DType.UInt8 : type)));
    Print($"{type} transposed+1", () => np.Add(np.Transpose(a), np.Transpose(b)));
    Print($"{type} reversed view", () => np.Add(reversed, reversed));
    Print($"{type} exp", () => np.Exp(a));
    Print($"{type} sum axis0", () => np.Sum(a, [0]));
    Print($"{type} sum axis1 reversed", () => np.Sum(reversed, [1]));
    Print($"{type} sum all", () => np.Sum(a));
    Print($"{type} mean axis0", () => np.Mean(a, [0]));
    Print($"{type} var axis1", () => np.Var(a, [1]));
    Print($"{type} max axis0", () => np.Max(a, [0]));
    Print($"{type} cumsum", () => np.CumSum(a, 1));
    Print($"{type} sort", () => np.Sort(a, 0));
    Print($"{type} matmul", () => np.MatMul(np.Transpose(a), b));
    Print($"{type} concatenate", () => np.Concatenate([a, a.Get(new Slice(null, null, -1))], 0));
}
Print("float64 solve", () => np.Solve(square, row));
Print("float64 singular values", () => np.SingularValues(x));
Print("float64 fft", () => Fft.FFT(x));
Print("complex128 fft", () => Fft.FFT(z, axis: 0));
Print("float64 sin sqrt", () => np.Sqrt(np.Multiply(np.Sin(x), np.Sin(x))));

// ---------------------------------------------------------------- fingerprints of Neural
var random = new Random(7);
var inputs = Values(64 * 8).Select(v => (float)v).ToArray();
var targets = Values(64 * 2).Select(v => (float)v).ToArray();
var net = new Perceptron<float>(random, 8, 32, 32, 2);
var optimizer = new Adam<float>(net.Parameters);
float TrainStep()
{
    optimizer.ZeroGrad();
    var loss = net.Forward(Variable<float>.From(inputs, 64, 8)).MeanSquaredError(Variable<float>.From(targets, 64, 2));
    loss.Backward();
    optimizer.Step();
    return loss.Item;
}
for (var i = 0; i < 50; i++) TrainStep();
prints.Add($"neural perceptron, 50 Adam steps: {Hash(MemoryMarshal.AsBytes<float>(net.Parameters.SelectMany(p => p.Value.ToArray()).ToArray()))}");
var gpt = new TinyGpt<float>(new GptOptions(Vocabulary: 20, Seed: 3));
prints.Add($"neural tiny gpt, forward: {Hash(MemoryMarshal.AsBytes<float>(gpt.Forward([[1, 2, 3, 4, 5, 6, 7, 8]]).Value.ToArray()))}");

// ---------------------------------------------------------------- timings
void Time(string name, int inner, Action action)
{
    for (var i = 0; i < inner; i++) action();
    var samples = new double[15];
    long allocated = 0;
    for (var s = 0; s < samples.Length; s++)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        var watch = Stopwatch.StartNew();
        for (var i = 0; i < inner; i++) action();
        samples[s] = watch.Elapsed.TotalMicroseconds / inner;
        allocated = (GC.GetAllocatedBytesForCurrentThread() - before) / inner;
    }
    Array.Sort(samples);
    times.Add($"{name,-34} {samples[7],12:F2} us {allocated,12} bytes");
}

var big = NDArray.FromArray(Values(1_000_000), 1000, 1000);
var big32 = big.AsType(DType.Float32);
var line = NDArray.FromArray(Values(1000), 1000);
var m = NDArray.FromArray(Values(512 * 512), 512, 512);
var small = NDArray.FromArray(Values(4), 4);
Time("add float64 1e6", 3, () => np.Add(big, big));
Time("add float32 1e6", 3, () => np.Add(big32, big32));
Time("multiply broadcast 1e6", 3, () => np.Multiply(big, line));
Time("add transposed 1e6", 1, () => np.Add(np.Transpose(big), big));
Time("exp float64 1e6", 1, () => np.Exp(big));
Time("sum all 1e6", 5, () => np.Sum(big));
Time("sum axis0 1e6", 3, () => np.Sum(big, [0]));
Time("var axis1 1e6", 3, () => np.Var(big, [1]));
Time("matmul float64 512", 1, () => np.MatMul(m, m));
Time("add 4 elements", 20000, () => np.Add(small, small));
Time("sum 4 elements", 20000, () => np.Sum(small));
Time("slice 4 elements", 20000, () => small.Get(new Slice(1, 3)));
Time("neural train step 64x8", 200, () => TrainStep());

// TensorPrimitives on the same data, into a buffer that already exists, against a plain loop.
var p = Values(1_000_000);
var q = Values(1_000_000);
var r = new double[1_000_000];
Time("loop add float64 1e6", 3, () => { for (var i = 0; i < r.Length; i++) r[i] = p[i] + q[i]; });
Time("primitives add float64 1e6", 3, () => TensorPrimitives.Add<double>(p, q, r));
Time("loop exp float64 1e6", 1, () => { for (var i = 0; i < r.Length; i++) r[i] = Math.Exp(p[i]); });
Time("primitives exp float64 1e6", 1, () => TensorPrimitives.Exp<double>(p, r));
double sink = 0;
Time("loop sum float64 1e6", 5, () => { double total = 0; for (var i = 0; i < p.Length; i++) total += p[i]; sink = total; });
Time("primitives sum float64 1e6", 5, () => sink = TensorPrimitives.Sum<double>(p));
var exact = 0;
var fromLibrary = new double[1_000_000];
TensorPrimitives.Exp<double>(p, fromLibrary);
for (var i = 0; i < p.Length; i++) if (BitConverter.DoubleToInt64Bits(fromLibrary[i]) != BitConverter.DoubleToInt64Bits(Math.Exp(p[i]))) exact++;
times.Add($"primitives exp differs from Math.Exp in {exact} of {p.Length} values");

File.WriteAllLines(Path.Combine(output, "fingerprints.txt"), prints);
File.WriteAllLines(Path.Combine(output, "timings.txt"), times);
Console.WriteLine($"{prints.Count} fingerprints, {prints.Count(p => p.Contains("Exception"))} of them are exceptions");
Console.WriteLine(string.Join("\n", times));
