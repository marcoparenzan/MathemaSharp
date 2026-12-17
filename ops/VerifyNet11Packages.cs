// Clean-room check of the packages in the local feed: a new console application that references them only as packages, restores into
// an empty cache (so nothing comes from an earlier build of the same version), and runs.
//
//   dotnet run --file ops/VerifyNet11Packages.cs
//
// Every run uses a new folder under D:\Dev\BuildArtifacts\net11-pack. It takes the newest version of each package in the feed.
#:property TargetFramework=net11.0
using System.Diagnostics;

string[] ids =
[
    "MathemaSharp.Core", "MathemaSharp.Arrays", "MathemaSharp.Kernels", "MathemaSharp.LinearAlgebra", "MathemaSharp.Fluids", "MathemaSharp.Geometry",
    "MathemaSharp.Learning", "MathemaSharp.Neural", "MathemaSharp.Quantum", "MathemaSharp.TimeSeries", "NDSharp", "NDSharp.Frame",
    "NDSharp.Image", "NDSharp.Mathema", "NDSharp.Plot", "NDSharp.Wavelets", "PlotSharp", "MatSharp.Interpreter",
    "MatSharp.NDSharp", "MatSharp.Plot", "MatSharp.CodeSharp", "PySharp.Interpreter", "PySharp.Pip", "PySharp.Numpy",
    "PySharp.Pandas", "PySharp.Matplotlib", "PySharp.Cv2", "PySharp.Pywt", "PySharp.Psycopg2", "PySharp.Pyodbc",
    "PySharp.Sqlite3", "PySharp.Torch", "PySharp.CodeSharp",
];

// the newest version of each package in the local feed, so that this list never goes stale
(string Id, string Version)[] packages = [.. ids.Select(id => (id, Latest(id)))];

static string Latest(string id)
{
    var name = new System.Text.RegularExpressions.Regex("^" + System.Text.RegularExpressions.Regex.Escape(id) + @"\.(\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?)\.nupkg$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    static string Order(string v) => System.Text.RegularExpressions.Regex.Replace(v.Contains('-') ? v : v + "-~", @"\d+", m => m.Value.PadLeft(6, '0'));
    return Directory.EnumerateFiles(@"D:\Dev\NuGetLocalFeed", id + ".*.nupkg").Select(f => name.Match(Path.GetFileName(f))).Where(m => m.Success)
        .Select(m => m.Groups[1].Value).OrderBy(Order, StringComparer.Ordinal).LastOrDefault() ?? throw new InvalidOperationException($"{id} is not in the local feed");
}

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
