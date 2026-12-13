// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace MathemaSharp.Kernels.Tests;

/// <summary>Algorithms are generic over the Generic Math interfaces (ARRAYS-PLAN.md in MathemaSharp): <c>double</c>, <c>float</c> and the
/// non-generic <c>Complex</c> appear only in the files listed here, each with the boundary that makes it necessary. A file that
/// converts or prints is added with its reason; code that only computes must be generic instead.</summary>
public partial class BoundaryTests
{
    static readonly Dictionary<string, string> Boundaries = new()
    {
        ["MathemaSharp.Arrays/ArraySorting.cs"] = "members for System.Numerics.Complex that forward to the generic ones",
        ["MathemaSharp.Arrays/ArrayStatistics.cs"] = "quantile probabilities, double as in NumPy and MATLAB",
        ["MathemaSharp.Core/Decimal128Interop.cs"] = "a factory named Complex, of Complex<Decimal128>",
        ["MathemaSharp.Core/PhysicalConstants.cs"] = "published constants",
        ["MathemaSharp.Fluids/FluidMechanics.cs"] = "published table",
        ["MathemaSharp.Fluids/LatticeBoltzmannD2Q9.cs"] = "a published constant",
        ["MathemaSharp.Geometry/Camera.cs"] = "literals converted into T",
        ["MathemaSharp.Kernels/Fourier.cs"] = "members for System.Numerics.Complex that forward to the generic ones",
        ["MathemaSharp.Kernels/Products.cs"] = "chooses the SIMD path behind a generic signature",
        ["MathemaSharp.Kernels/Reductions.cs"] = "NaN literal converted into T",
        ["MathemaSharp.Kernels/Sorting.cs"] = "members for System.Numerics.Complex that forward to the generic ones",
        ["MathemaSharp.Kernels/Statistics.cs"] = "quantile probabilities, double as in NumPy and MATLAB",
        ["MathemaSharp.Kernels/WaveletFilters.g.cs"] = "published constants",
        ["MathemaSharp.Kernels/Wavelets.cs"] = "published constants, converted into T",
        ["MathemaSharp.LinearAlgebra/DenseLinearAlgebra.cs"] = "tolerance literals converted into T",
        ["MathemaSharp.LinearAlgebra/GeneralEigen.cs"] = "member for System.Numerics.Complex that forwards, and literals converted into T",
        ["MathemaSharp.Neural/Variable.Ops.cs"] = "literals converted into T",
        ["MathemaSharp.TimeSeries/Interop.cs"] = "facade for hosts that cannot call generic methods",
        ["MathemaSharp.TimeSeries/Num.cs"] = "literals converted into T",
        ["MathemaSharp.TimeSeries/Simulation.cs"] = "random draws",
        ["MathemaSharp.TimeSeries/Stl.cs"] = "a window length computed from the parameters",
    };

    // whole projects whose sources are checked
    static readonly string[] Projects = ["MathemaSharp.Arrays", "MathemaSharp.Core", "MathemaSharp.Fluids", "MathemaSharp.Geometry", "MathemaSharp.Kernels", "MathemaSharp.Learning", "MathemaSharp.LinearAlgebra", "MathemaSharp.Neural", "MathemaSharp.Quantum", "MathemaSharp.TimeSeries"];

    [GeneratedRegex(@"\b(double|float)\b|(?<!\.)\b(Double|Single)\b|\bSystem\.(Double|Single)\b|\bComplex\b(?!\s*<|\s*\.\s*Complex)")]
    private static partial Regex NonGeneric();

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex BlockComment();

    [GeneratedRegex(@"""(?:\\.|[^""\\\r\n])*""")]
    private static partial Regex Literal();

    static HashSet<string> FilesThatMention([CallerFilePath] string thisFile = "")
    {
        var root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, @"../../libs"));
        var found = new HashSet<string>();
        foreach (var project in Projects)
            foreach (var path in Directory.EnumerateFiles(Path.Combine(root, project), "*.cs", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(root, path).Replace('\\', '/');
                if (relative.Contains("/obj/") || relative.Contains("/bin/")) continue;
                var code = BlockComment().Replace(File.ReadAllText(path), "");
                if (code.Split('\n').Any(line => NonGeneric().IsMatch(Literal().Replace(line, "\"\"").Split("//")[0])))
                    found.Add(relative);
            }
        return found;
    }

    [Fact]
    public void OnlyTheBoundaryFilesUseANonGenericNumber() =>
        Assert.Empty(FilesThatMention().Where(file => !Boundaries.ContainsKey(file)).Order());

    [Fact]
    public void TheListHasNoFileThatNoLongerNeedsIt()
    {
        var found = FilesThatMention();
        Assert.Empty(Boundaries.Keys.Where(file => !found.Contains(file)).Order());
    }
}
