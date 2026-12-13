// Clean-room check of the packages in the local feed: a new console application that references them only as packages, restores into
// an empty cache (so nothing comes from an earlier build of the same version), and runs.
//
//   dotnet run --file ops/VerifyNet11Packages.cs
//
// Every run uses a new folder under D:\Dev\BuildArtifacts\net11-pack. The versions below are the ones released together.
#:property TargetFramework=net11.0
using System.Diagnostics;

(string Id, string Version)[] packages =
[
    ("MathemaSharp.Core", "0.2.1-net11-preview.35"), ("MathemaSharp.Arrays", "0.1.0-net11-preview.1"), ("MathemaSharp.Kernels", "0.2.0-net11-preview.1"),
    ("MathemaSharp.LinearAlgebra", "0.3.0-net11-preview.1"), ("MathemaSharp.Fluids", "0.2.0-net11-preview.1"), ("MathemaSharp.Geometry", "0.2.0-net11-preview.1"),
    ("MathemaSharp.Learning", "0.2.0-net11-preview.1"), ("MathemaSharp.Neural", "0.2.0-net11-preview.1"), ("MathemaSharp.Quantum", "0.3.0-net11-preview.1"),
    ("MathemaSharp.TimeSeries", "0.3.0-net11-preview.1"),
    ("NDSharp", "2.8.1-net11-preview.4"), ("NDSharp.Frame", "2.5.1-net11-preview.2"), ("NDSharp.Image", "2.5.1-net11-preview.2"),
    ("NDSharp.Mathema", "0.1.0-net11-preview.1"), ("NDSharp.Plot", "2.6.3-net11-preview.3"), ("NDSharp.Wavelets", "2.5.1-net11-preview.2"),
    ("PlotSharp", "0.1.1-net11-preview.3"),
    ("MatSharp.Interpreter", "0.1.1-net11-preview.9"), ("MatSharp.NDSharp", "0.1.1-net11-preview.6"), ("MatSharp.Plot", "0.1.1-net11-preview.4"),
    ("MatSharp.CodeSharp", "0.1.0-net11-preview.3"),
    ("PySharp.Interpreter", "2.6.1-net11-preview.5"), ("PySharp.Pip", "2.5.1-net11-preview.2"), ("PySharp.Numpy", "2.5.1-net11-preview.4"),
    ("PySharp.Pandas", "2.5.1-net11-preview.2"), ("PySharp.Matplotlib", "2.5.1-net11-preview.3"), ("PySharp.Cv2", "2.5.1-net11-preview.2"),
    ("PySharp.Pywt", "2.5.1-net11-preview.2"), ("PySharp.Psycopg2", "2.5.1-net11-preview.2"), ("PySharp.Pyodbc", "2.5.1-net11-preview.4"),
    ("PySharp.Sqlite3", "2.5.1-net11-preview.3"), ("PySharp.Torch", "2.5.1-net11-preview.2"), ("PySharp.CodeSharp", "0.1.0-net11-preview.2"),
];

var root = Path.Combine(@"D:\Dev\BuildArtifacts\net11-pack", "consumer-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
var project = Path.Combine(root, "app");
Directory.CreateDirectory(project);
var cache = Path.Combine(root, "packages");

File.WriteAllText(Path.Combine(project, "Consumer.csproj"), $"""
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework><Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings>
    <RestorePackagesPath>{cache}</RestorePackagesPath></PropertyGroup>
  <ItemGroup>
{string.Join('\n', packages.Select(p => $"    <PackageReference Include=\"{p.Id}\" Version=\"[{p.Version}]\" />"))}
  </ItemGroup>
</Project>
""");
File.WriteAllText(Path.Combine(project, "NuGet.Config"), """
<configuration>
  <packageSources><clear/><add key="local" value="D:\Dev\NuGetLocalFeed"/><add key="nuget.org" value="https://api.nuget.org/v3/index.json"/></packageSources>
  <packageSourceMapping><clear/>
    <packageSource key="local"><package pattern="MathemaSharp.*"/><package pattern="NDSharp*"/><package pattern="PySharp*"/><package pattern="MatSharp*"/><package pattern="PlotSharp*"/><package pattern="CodeSharp*"/></packageSource>
    <packageSource key="nuget.org"><package pattern="*"/></packageSource>
  </packageSourceMapping>
</configuration>
""");
File.WriteAllText(Path.Combine(project, "Program.cs"), """"
using System.Numerics;
using MathemaSharp.Arrays;
using NDSharp;
using NDSharp.Frame;
using PySharpLib;

static void Check(bool condition, string what) { if (!condition) throw new Exception(what + " failed"); Console.WriteLine("ok  " + what); }

// one array, two faces: the dynamic one and the typed one over the same buffer
var dynamic = np.Reshape(np.Arange(0, 6).AsType(DType.Float64), [2, 3]);
NDArray<double> typed = dynamic.AsTyped<double>();
typed[1, 2] = 50;
Check(np.Sum(dynamic).GetDouble(0) == 60 && typed.Sum().Item == 60, "typed view of a dynamic array");

var tiny = Decimal128.Parse("1e-25", System.Globalization.CultureInfo.InvariantCulture);
var exact = NDArray<Decimal128>.Vector(Decimal128.One, tiny);
Check(exact.Sum().Item - Decimal128.One == tiny, "Decimal128 precision");

var ranks = Window.Rank(Column.FromDoubles([3, double.NaN, 1]), "dense", true, false, "top");
Check(ranks.DoubleAt(1) == 1 && ranks.DoubleAt(2) == 2 && ranks.DoubleAt(0) == 3, "Frame rank on the shared kernel");

var python = new StringWriter();
var engine = new PyEngine(python);
PySharpLib.Numpy.NumpyRegistration.Register(engine.Importer);
PySharpLib.Pandas.PandasRegistration.Register(engine.Importer);
PySharpLib.Pywt.PywtRegistration.Register(engine.Importer);
engine.Run("""
import numpy as np, pandas as pd, pywt
a = np.arange(6.0).reshape(2, 3)
print(float(a.sum(axis=0)[2]))
s = pd.Series([1.0, 2.0, 4.0, 8.0])
print(float(s.rolling(2).mean().iloc[-1]))
cA, cD = pywt.dwt([1.0, 1.0, 1.0, 1.0], 'haar')
print(round(float(cA[0]), 6))
""");
Check(python.ToString().ReplaceLineEndings("\n") == "7.0\n6.0\n1.414214\n", "packaged PySharp with numpy, pandas and pywt: " + python);

var matlab = new MatSharpLib.MatEngine();
var solved = (MatSharpLib.Runtime.Mat)matlab.Eval("[4 1; 2 3] \\ [1; 2]");
Check(Math.Abs(solved.Re[0] - 0.1) < 1e-12 && Math.Abs(solved.Re[1] - 0.6) < 1e-12, "packaged MatSharp solve");
var precise = (MatSharpLib.Runtime.Mat)matlab.Eval("prod(size(qr([1 1; 1 2; 1 3], 0)))");
Check(precise.Re[0] == 4, "packaged MatSharp economy QR");
Console.WriteLine("All packaged checks passed.");
"""");

foreach (var arguments in new[] { new[] { "restore" }, ["build", "--no-restore", "-c", "Release"], ["run", "--no-build", "-c", "Release"] })
{
    var start = new ProcessStartInfo("dotnet") { WorkingDirectory = project, UseShellExecute = false };
    foreach (var argument in arguments) start.ArgumentList.Add(argument);
    using var child = Process.Start(start)!;
    child.WaitForExit();
    if (child.ExitCode != 0) return child.ExitCode;
}
Console.WriteLine("Folder: " + root);
return 0;
