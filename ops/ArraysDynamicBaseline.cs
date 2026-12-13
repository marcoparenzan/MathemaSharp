// Behaviour of NDSharp, one line per case, to compare before and after it delegates to MathemaSharp.Arrays (ARRAYS-PLAN.md, phase 5).
// Run from the repository root:  dotnet run -c Release ops/ArraysDynamicBaseline.cs -- <output file>
// A line holds the dtype, shape, strides, whether the result shares the buffer of the first operand, and a hash of the values;
// or the type and message of the exception. Two runs on the same code give the same file.
#:property TargetFramework=net11.0
#:property PublishAot=false
#:project ../../NDSharp/src/NDSharp/NDSharp.csproj
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using NDSharp;

var output = args.Length > 0 ? args[0] : @"D:\Dev\BuildArtifacts\MathemaSharp\arrays-baseline\dynamic.txt";
Directory.CreateDirectory(Path.GetDirectoryName(output)!);
var lines = new List<string>();

string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexString(SHA256.HashData(bytes))[..16];
string Describe(NDArray a, NDArray? source)
{
    var c = a.Copy();
    var bytes = c.Buffer switch
    {
        bool[] v => MemoryMarshal.AsBytes<bool>(v).ToArray(),
        sbyte[] v when c.DType == DType.Int8 => MemoryMarshal.AsBytes<sbyte>(v).ToArray(),
        byte[] v => v,
        short[] v => MemoryMarshal.AsBytes<short>(v).ToArray(),
        ushort[] v => MemoryMarshal.AsBytes<ushort>(v).ToArray(),
        int[] v => MemoryMarshal.AsBytes<int>(v).ToArray(),
        uint[] v => MemoryMarshal.AsBytes<uint>(v).ToArray(),
        long[] v => MemoryMarshal.AsBytes<long>(v).ToArray(),
        ulong[] v => MemoryMarshal.AsBytes<ulong>(v).ToArray(),
        Half[] v => MemoryMarshal.AsBytes<Half>(v).ToArray(),
        float[] v => MemoryMarshal.AsBytes<float>(v).ToArray(),
        double[] v => MemoryMarshal.AsBytes<double>(v).ToArray(),
        Complex[] v => MemoryMarshal.AsBytes<Complex>(v).ToArray(),
        var other => throw new NotSupportedException(other.GetType().Name),
    };
    var view = source is null ? "" : ReferenceEquals(a.Buffer, source.Buffer) ? $" view@{a.Offset}:{string.Join(",", a.Strides)}" : " new";
    return $"{a.DType} [{string.Join(",", a.Shape)}]{view} {Hash(bytes)}";
}
void Case(string name, Func<NDArray> f, NDArray? source = null)
{
    try { lines.Add($"{name}: {Describe(f(), source)}"); }
    catch (Exception e) { lines.Add($"{name}: {e.GetType().Name}: {e.Message.ReplaceLineEndings(" ")}"); }
}

// ---------------------------------------------------------------- inputs, from our own generator
ulong state = 0x9E3779B97F4A7C15;
ulong Next() { state ^= state << 13; state ^= state >> 7; state ^= state << 17; return state; }
double[] specials = [0.0, -0.0, 1.0, -1.0, 2.5, -2.5, 0.5, double.NaN, double.PositiveInfinity, double.NegativeInfinity, 1e300, -1e-300, 127, -128, 255, 65504];
double Value(int i) => i < specials.Length ? specials[(int)(Next() % (ulong)specials.Length)] : (long)(Next() % 4001) / 100.0 - 20;
long Integer() => (Next() % 4) switch { 0 => (long)Next(), 1 => (long)(Next() % 7) - 3, 2 => (long)(Next() % 300) - 150, _ => (long)(Next() % 70000) - 35000 };

DType[] numeric = [DType.Bool, DType.Int8, DType.UInt8, DType.Int16, DType.UInt16, DType.Int32, DType.UInt32, DType.Int64, DType.UInt64,
    DType.Float16, DType.Float32, DType.Float64, DType.Complex64, DType.Complex128];

NDArray Make(DType dtype, params int[] shape)
{
    int n = 1;
    foreach (var d in shape) n *= d;
    if (dtype.IsComplex())
    {
        var c = NDArray.FromArray(Enumerable.Range(0, n).Select(_ => new Complex(Value((int)(Next() % 40)), Value((int)(Next() % 40)))).ToArray(), n);
        return np.Reshape(c.AsType(dtype), shape);
    }
    if (dtype.IsFloat()) return np.Reshape(NDArray.FromArray(Enumerable.Range(0, n).Select(_ => Value((int)(Next() % 60))).ToArray(), n).AsType(dtype), shape);
    if (dtype == DType.Bool) return np.Reshape(NDArray.FromArray(Enumerable.Range(0, n).Select(_ => Next() % 3 != 0).ToArray(), n), shape);
    return np.Reshape(NDArray.FromArray(Enumerable.Range(0, n).Select(_ => Integer()).ToArray(), n).AsType(dtype), shape);
}

// The same values in the layouts a result can come from.
(string Name, NDArray Array)[] Layouts(DType dtype)
{
    var plain = Make(dtype, 4, 6);
    var wide = Make(dtype, 8, 12);
    return
    [
        ("plain", plain),
        ("transposed", np.Transpose(Make(dtype, 6, 4))),
        ("reversed", np.Flip(Make(dtype, 4, 6))),
        ("stepped", wide.Get(new Slice(0, 8, 2), new Slice(1, 12, 2))),
        ("row", Make(dtype, 6)),
        ("column", Make(dtype, 4, 1)),
        ("scalar", Make(dtype)),
        ("empty", Make(dtype, 0, 6)),
    ];
}
var layouts = numeric.ToDictionary(d => d, Layouts);
var weak = new (string, NDArray)[] { ("wInt", NDArray.WeakScalar(3L)), ("wNeg", NDArray.WeakScalar(-2L)), ("wBig", NDArray.WeakScalar(70000L)),
    ("wFloat", NDArray.WeakScalar(2.5)), ("wBool", NDArray.WeakScalar(true)), ("wComplex", NDArray.WeakScalar(new Complex(1, -2))) };
var temporal = new[] { DType.DateTime64S, DType.TimeDelta64S, DType.TimeDelta64Ms }.Select(d =>
    (d, NDArray.FromArray(Enumerable.Range(0, 24).Select(i => i == 5 ? long.MinValue : (long)(Next() % 100000) - 50000).ToArray(), 4, 6).AsType(d))).ToArray();

// ---------------------------------------------------------------- binary operations
(string, Func<NDArray, NDArray, NDArray>)[] binary =
[
    ("add", np.Add), ("subtract", np.Subtract), ("multiply", np.Multiply), ("divide", np.Divide), ("floor_divide", np.FloorDivide), ("mod", np.Mod),
    ("fmod", np.Fmod), ("power", np.Power), ("arctan2", np.Arctan2), ("hypot", np.Hypot), ("maximum", np.Maximum), ("minimum", np.Minimum),
    ("equal", np.Equal), ("not_equal", np.NotEqual), ("less", np.Less), ("less_equal", np.LessEqual), ("greater", np.Greater), ("greater_equal", np.GreaterEqual),
    ("bitwise_and", np.BitwiseAnd), ("bitwise_or", np.BitwiseOr), ("bitwise_xor", np.BitwiseXor), ("left_shift", np.LeftShift), ("right_shift", np.RightShift),
    ("logical_and", np.LogicalAnd), ("logical_or", np.LogicalOr), ("logical_xor", np.LogicalXor),
];
foreach (var (op, f) in binary)
{
    foreach (var d in numeric)
    {
        var l = layouts[d];
        for (int i = 0; i < l.Length; i++) Case($"{op} {d} plain,{l[i].Name}", () => f(l[0].Array, l[i].Array));
        Case($"{op} {d} transposed,reversed", () => f(l[1].Array, l[2].Array));
        Case($"{op} {d} stepped,row", () => f(l[3].Array, l[4].Array));
        Case($"{op} {d} column,row", () => f(l[5].Array, l[4].Array));
        foreach (var (name, w) in weak) { Case($"{op} {d} plain,{name}", () => f(l[0].Array, w)); Case($"{op} {d} {name},row", () => f(w, l[4].Array)); }
    }
    foreach (var a in numeric)
        foreach (var b in numeric)
            if (a != b) Case($"{op} mixed {a},{b}", () => f(layouts[a][0].Array, layouts[b][4].Array));
    Case($"{op} incompatible", () => f(Make(DType.Float64, 2, 3), Make(DType.Float64, 4)));
    foreach (var (da, a) in temporal)
    {
        foreach (var (db, b) in temporal) Case($"{op} {da},{db}", () => f(a, b));
        Case($"{op} {da},int64", () => f(a, layouts[DType.Int64][0].Array));
    }
}

// ---------------------------------------------------------------- unary operations
(string, Func<NDArray, NDArray>)[] unary =
[
    ("negative", np.Negative), ("positive", np.Positive), ("abs", np.Abs), ("sign", np.Sign), ("square", np.Square), ("sqrt", np.Sqrt), ("cbrt", np.Cbrt),
    ("exp", np.Exp), ("exp2", np.Exp2), ("expm1", np.Expm1), ("log", np.Log), ("log2", np.Log2), ("log10", np.Log10), ("log1p", np.Log1p),
    ("sin", np.Sin), ("cos", np.Cos), ("tan", np.Tan), ("arcsin", np.Arcsin), ("arccos", np.Arccos), ("arctan", np.Arctan),
    ("sinh", np.Sinh), ("cosh", np.Cosh), ("tanh", np.Tanh), ("arcsinh", np.Arcsinh), ("arccosh", np.Arccosh), ("arctanh", np.Arctanh),
    ("reciprocal", np.Reciprocal), ("rint", np.Rint), ("floor", np.Floor), ("ceil", np.Ceil), ("trunc", np.Trunc), ("invert", np.Invert),
    ("logical_not", np.LogicalNot), ("isnan", np.IsNan), ("isinf", np.IsInf), ("isfinite", np.IsFinite), ("signbit", np.SignBit),
    ("round0", a => np.Round(a)), ("round2", a => np.Round(a, 2)), ("round-1", a => np.Round(a, -1)),
    ("degrees", np.Degrees), ("radians", np.Radians), ("real", np.Real), ("imag", np.Imag), ("conj", np.Conj), ("angle", a => np.Angle(a)),
];
foreach (var (op, f) in unary)
{
    foreach (var d in numeric)
        foreach (var (name, a) in layouts[d]) Case($"{op} {d} {name}", () => f(a));
    foreach (var (d, a) in temporal) Case($"{op} {d}", () => f(a));
}

// ---------------------------------------------------------------- selection, casts, assignment
foreach (var d in numeric)
{
    var l = layouts[d];
    var mask = layouts[DType.Bool];
    Case($"where {d} plain", () => np.Where(mask[0].Array, l[1].Array, l[2].Array));
    Case($"where {d} broadcast", () => np.Where(mask[5].Array, l[4].Array, l[6].Array));
    Case($"where {d} mask-int", () => np.Where(layouts[DType.Int32][0].Array, l[0].Array, NDArray.WeakScalar(1L)));
    Case($"clip {d}", () => np.Clip(l[0].Array, NDArray.WeakScalar(-1L), NDArray.WeakScalar(3L)));
    Case($"clip {d} arrays", () => np.Clip(l[0].Array, l[4].Array, null));
    foreach (var to in numeric)
        foreach (int k in new[] { 0, 1, 2, 3, 6, 7 }) Case($"astype {d}->{to} {l[k].Name}", () => l[k].Array.AsType(to));
    foreach (var (name, a) in l)
    {
        Case($"copy {d} {name}", () => a.Copy());
        Case($"assign {d} {name}", () => { var t = np.Zeros([4, 6], d); Assign.Copy(t, a, Casting.Unsafe); return t; });
        Case($"assign-reversed {d} {name}", () => { var t = np.Zeros([4, 6], d); Assign.Copy(np.Flip(t), a, Casting.Unsafe); return t; });
    }
    Case($"assign-overlap {d}", () => { var t = l[0].Array.Copy(); Assign.Copy(t.Get(new Slice(1, 4)), t.Get(new Slice(0, 3)), Casting.Unsafe); return t; });
    Case($"assign-overlap-reverse {d}", () => { var t = l[0].Array.Copy(); Assign.Copy(t, np.Flip(t), Casting.Unsafe); return t; });
    foreach (var to in numeric) Case($"assign-casting {d}->{to}", () => { var t = np.Zeros([4, 6], to); Assign.Copy(t, l[0].Array, Casting.SameKind); return t; });
}
foreach (var (d, a) in temporal) { Case($"copy {d}", () => np.Flip(a).Copy()); Case($"where {d}", () => np.Where(layouts[DType.Bool][0].Array, a, np.Flip(a))); }

// ---------------------------------------------------------------- shapes and views
foreach (var d in new[] { DType.Float64, DType.Int16, DType.Complex64, DType.Bool })
{
    var l = layouts[d];
    foreach (var (name, a) in l)
    {
        void View(string op, Func<NDArray> f) => Case($"{op} {d} {name}", f, a);
        foreach (var shape in new int[][] { [24], [-1], [2, 12], [3, -1], [2, 2, 6], [6, 4], [1, 4, 6, 1], [5, 5], [-1, -1], [-2, 3], [0, 6], [] })
            View($"reshape({string.Join(",", shape)})", () => np.Reshape(a, shape));
        View("ravel", () => np.Ravel(a));
        View("flatten", () => np.Flatten(a));
        View("transpose", () => np.Transpose(a));
        View("transpose(1,0)", () => np.Transpose(a, [1, 0]));
        View("transpose(-1,0)", () => np.Transpose(a, [-1, 0]));
        View("transpose(0,0)", () => np.Transpose(a, [0, 0]));
        View("swapaxes", () => np.SwapAxes(a, 0, -1));
        View("swapaxes-bad", () => np.SwapAxes(a, 0, 5));
        View("moveaxis", () => np.MoveAxis(a, 0, 1));
        foreach (int axis in new[] { 0, 1, 2, -1, -3, 4 }) View($"expand_dims({axis})", () => np.ExpandDims(a, axis));
        View("squeeze", () => np.Squeeze(a));
        foreach (int axis in new[] { 0, 1, -1, 3 }) View($"squeeze({axis})", () => np.Squeeze(a, axis));
        View("broadcast_to(3,4,6)", () => np.BroadcastTo(a, [3, 4, 6]));
        View("broadcast_to(4,6)", () => np.BroadcastTo(a, [4, 6]));
        View("broadcast_to(6)", () => np.BroadcastTo(a, [6]));
        View("flip", () => np.Flip(a));
        View("flip(1)", () => np.Flip(a, 1));
        View("flip(-1,0)", () => np.Flip(a, -1, 0));
        View("fliplr", () => np.Fliplr(a));
        View("flipud", () => np.Flipud(a));
        View("atleast1d", () => np.AtLeast1d(a));
        View("atleast2d", () => np.AtLeast2d(a));
        foreach (int? axis in new int?[] { null, 0, 1 })
        {
            View($"roll(3,{axis})", () => np.Roll(a, 3, axis));
            View($"roll(-1,{axis})", () => np.Roll(a, -1, axis));
            View($"repeat(2,{axis})", () => np.Repeat(a, 2, axis));
        }
        View("tile(2)", () => np.Tile(a, 2));
        View("tile(2,3)", () => np.Tile(a, 2, 3));
        foreach (var mode in new[] { "edge", "reflect", "symmetric", "wrap" }) View($"pad-{mode}", () => np.PadIndexed(a, [(2, 1)], mode));
        View("pad-constant", () => np.PadConstant(a, [(1, 2)]));
        View("pad-value", () => np.PadConstant(a, [(1, 2)], 7L));
        View("concatenate0", () => np.Concatenate([a, a], 0));
        View("concatenate-1", () => np.Concatenate([a, a], -1));
        View("stack", () => np.Stack([a, a], 0));
        View("stack-1", () => np.Stack([a, a], -1));
        View("vstack", () => np.VStack([a, a]));
        View("hstack", () => np.HStack([a, a]));
        View("dstack", () => np.DStack([a, a]));
    }
    Case($"concatenate {d} mixed", () => np.Concatenate([l[0].Array, Make(DType.Float32, 2, 6), Make(DType.Int8, 1, 6)], 0));
    Case($"concatenate {d} rank", () => np.Concatenate([l[0].Array, l[4].Array], 0));
    Case($"concatenate {d} size", () => np.Concatenate([l[0].Array, Make(d, 2, 5)], 0));
    Case($"concatenate {d} none", () => np.Concatenate([], 0));
    Case($"stack {d} shapes", () => np.Stack([l[0].Array, l[1].Array, l[4].Array], 0));
}

// ---------------------------------------------------------------- reductions and scans
foreach (var d in numeric)
    foreach (var (name, a) in layouts[d])
    {
        foreach (var (axisName, axis) in new (string, int[]?)[] { ("all", null), ("0", [0]), ("1", [-1]), ("01", [1, 0]) })
            foreach (bool keep in new[] { false, true })
            {
                var id = $"{d} {name} axis={axisName} keep={keep}";
                Case($"sum {id}", () => np.Sum(a, axis, keep));
                Case($"prod {id}", () => np.Prod(a, axis, keep));
                Case($"max {id}", () => np.Max(a, axis, keep));
                Case($"min {id}", () => np.Min(a, axis, keep));
                Case($"mean {id}", () => np.Mean(a, axis, keep));
                Case($"var {id}", () => np.Var(a, axis, keep));
                Case($"std {id}", () => np.Std(a, axis, keep, 1));
                Case($"any {id}", () => np.Any(a, axis, keep));
                Case($"all {id}", () => np.All(a, axis, keep));
                Case($"ptp {id}", () => np.Ptp(a, axis, keep));
                Case($"count_nonzero {id}", () => np.CountNonzero(a, axis, keep));
            }
        foreach (int? axis in new int?[] { null, 0, -1 })
        {
            Case($"argmax {d} {name} {axis}", () => np.ArgMax(a, axis));
            Case($"argmin {d} {name} {axis}", () => np.ArgMin(a, axis));
            Case($"cumsum {d} {name} {axis}", () => np.CumSum(a, axis));
            Case($"cumprod {d} {name} {axis}", () => np.CumProd(a, axis));
        }
        foreach (var to in new[] { DType.Int8, DType.Float32, DType.Complex128 })
        {
            Case($"sum-dtype {d} {name} {to}", () => np.Sum(a, [0], false, to));
            Case($"mean-dtype {d} {name} {to}", () => np.Mean(a, [0], false, to));
        }
    }
foreach (var (d, a) in temporal) { Case($"sum {d}", () => np.Sum(a, [0])); Case($"max {d}", () => np.Max(a)); Case($"mean {d}", () => np.Mean(a)); }

// ---------------------------------------------------------------- products
foreach (var d in numeric)
{
    var m = Make(d, 5, 4); var n = Make(d, 4, 3); var v = Make(d, 4); var batch = Make(d, 2, 1, 5, 4); var other = Make(d, 3, 4, 3);
    var square = Make(d, 4, 4);
    Case($"matmul {d} mm", () => np.MatMul(m, n));
    Case($"matmul {d} transposed", () => np.MatMul(np.Transpose(n), np.Transpose(m)));
    Case($"matmul {d} reversed", () => np.MatMul(np.Flip(m), np.Flip(n)));
    Case($"matmul {d} mv", () => np.MatMul(m, v));
    Case($"matmul {d} vm", () => np.MatMul(v, n));
    Case($"matmul {d} vv", () => np.MatMul(v, v));
    Case($"matmul {d} batch", () => np.MatMul(batch, other));
    Case($"matmul {d} mismatch", () => np.MatMul(m, m));
    Case($"matmul {d} scalar", () => np.MatMul(m, Make(d)));
    Case($"matmul {d} empty", () => np.MatMul(Make(d, 0, 4), n));
    Case($"matmul {d} mixed", () => np.MatMul(m, Make(DType.Float32, 4, 2)));
    Case($"dot {d} scalar", () => np.Dot(m, Make(d)));
    Case($"dot {d} nd", () => np.Dot(batch, v));
    Case($"dot {d} nd-nd", () => np.Dot(batch, other));
    Case($"outer {d}", () => np.Outer(v, Make(d, 2, 3)));
    Case($"inner {d}", () => np.Inner(m, square));
    Case($"trace {d}", () => np.Trace(m));
    Case($"trace {d} offset", () => np.Trace(other, 1, 1, 2));
    foreach (double ord in new[] { 0, 1, 2, 3, double.PositiveInfinity, double.NegativeInfinity }) Case($"norm{ord} {d}", () => np.Norm(m, ord, [1]));
    Case($"norm {d}", () => np.Norm(m));
}

File.WriteAllLines(output, lines);
Console.WriteLine($"{lines.Count} cases, {lines.Count(l => l.Contains("Exception: "))} errors -> {output}");
