# Usage

## Special functions: the Bessel function of the first kind (2026-12-24)

`MathemaSharp.Core` 0.2.1-net11-preview.36 (source; not packed yet):

```csharp
using MathemaSharp.Core;

double j0 = SpecialFunctions.BesselJ(0, 2.404825557695773);   // about 0: the first zero of J0
double j1 = SpecialFunctions.BesselJ(1, 5.0);                 // -0.327579137591465
double jh = SpecialFunctions.BesselJ(0.5, 1.0);               // sqrt(2/pi) sin 1
```

Real order and real argument; a negative argument needs an integer order (otherwise NaN). Accuracy and method: OPENPOINTS "Bessel function of the first kind in Core".

## Arrays: one typed array under the dynamic one (2026-12-12, merged 2026-12-13)

Install from the local feed (`D:\Dev\NuGetLocalFeed`, packed 2026-12-13 from the branch):

```powershell
dotnet add package MathemaSharp.Arrays --version 0.1.0-net11-preview.1
```

The other libraries released with it: `Kernels`, `Fluids`, `Geometry`, `Learning` and `Neural` 0.2.0-net11-preview.2;
`LinearAlgebra` 0.3.0-net11-preview.3, `Quantum` and `TimeSeries` 0.3.0-net11-preview.1.

```csharp
using MathemaSharp.Arrays;

var a = NDArray<double>.From(new double[,] { { 1, 2, 3 }, { 4, 5, 6 } });
var reversed = a.View(.., Selector.Slice(step: -1));   // a view: no copy
var shifted = a + NDArray<double>.Vector(10, 20, 30);  // broadcasting
var columns = a.Sum([0]);                              // 5, 7, 9
var product = a.MatMul(a.Transpose());                 // 2 × 2
```

## Current independent binary power/logarithm corpus

Pow and Log(x,base) now have 78 finite exact-input binary64 mpmath references,
with rounding stable at 160/200 digits and two byte-identical regenerations.
Measured maxima: Pow 0 ULP, LogBase 1 ULP in the ordered-bit metric (including
signed-zero distinction). Mathematical zero is canonical +0 in this oracle;
signed-zero BCL contracts remain tested separately. Acceptance stays 1 ULP.
Run `dotnet run --file ops/VerifyTrigOracle.cs -- --binary` from MathemaSharp;
external pinned mpmath prerequisite is unchanged. Default trig mode was rerun,
with all 110 references unchanged and still passing. No production API change.
Release baseline: 672 passed (Core 365); after: 674 passed (Core 367), zero failures/skips;
build zero warnings/errors. Full post-change gate passed 33/33 with `--no-images`:
`D:\Dev\BuildArtifacts\ecosystem-validation\20261102-001532`. No notebook output changed.
Independent evidence remains sampled/current-platform, not universal correct rounding.
Evidence: `D:\Dev\BuildArtifacts\validation\binary-oracle\report.json` and
`D:\Dev\BuildArtifacts\handoff\core-step1-binary-oracle`.

## Current binary power and arbitrary-base logarithm

`Pow(x, y)` and `Log(x, newBase)` now have scalar and equal-input-length span forms.
Weakest IPowerFunctions/ILogarithmicFunctions constraints forward dedicated BCL calls,
without conversion or log-ratio rewrite. Six IEEE formats verify special-value matrices,
analytic anchors, scalar/span bits, in-place on either/both inputs, pre-write length
and overlap rejection, safe readonly overlap, unchanged tails/inputs and warmed-double
zero managed allocations. Custom T may allocate or throw without rollback.
Release baseline: 665 passed (Core 358); after: 672 passed (Core 365), zero failures/skips.
Build: zero warnings/errors. Core preview.35 is source-only. Full-family gate passed
33/33 with `--no-images`: `D:\Dev\BuildArtifacts\ecosystem-validation\20261101-235736`.
Core/12 added only four generated binary declarations; code cells were unchanged.
Independent accuracy, complex shapes and builtin adoption remain pending;
common-core step 1 is partial.
Evidence: `D:\Dev\BuildArtifacts\handoff\core-step1-binary-math`.

## Current base-two/base-ten small-argument variants

`Exp2M1`, `Exp10M1`, `Log2P1` and `Log10P1` now have scalar and span forms.
Dedicated BCL operations are used; zero inputs are returned unchanged to preserve
sign, matching existing ExpM1/LogP1 policy. Six IEEE formats verify domains, special
values, subnormals, near-zero and boundary samples, scalar/span bit parity, in-place,
untouched tails/inputs and pre-write dimension/overlap rejection. Warmed double
calls allocate zero managed bytes on this runtime; custom T may throw without rollback.
Baseline first run failed an existing inverse-trig allocation assertion (+8000 bytes),
before code changes. Three isolated runs and full solution rerun passed unchanged;
cause remains unknown, not fixed or waived. Green baseline: 652 passed (Core 345).
After: 665 passed (Core 358), zero failures/skips; build zero warnings/errors.
Core preview.34 is source-only. Full-family gate passed 33/33 with `--no-images`:
`D:\Dev\BuildArtifacts\ecosystem-validation\20261101-234051`.
Core/12 added only eight generated declarations; code cells were unchanged.
Independent accuracy, complex shapes and builtin adoption remain pending; step 1 partial.
Evidence: `D:\Dev\BuildArtifacts\handoff\core-step1-base-variants`.

## Current independent binary64 trigonometric accuracy corpus

Seven existing functions (Sin/Cos/Tan/Asin/Acos/Atan/Atan2) now have 110 independent
finite binary64 references, reconstructed from exact input ratios and generated by
external pinned mpmath 1.3.0 at 160/200 digits. Both precisions round to identical
reference bits; two complete regenerations have identical SHA256. Measured maximum
on this runtime: 0 ULP for all seven; acceptance remains 1 ULP, not a universal bound.
Tests consume the frozen fixture without Python. Release baseline: 645 passed
(Core 338); after: 652 passed (Core 345), zero failures/skips; build zero warnings/errors.
First verifier failed because reflection JSON serialization is disabled; report writer
corrected to Utf8JsonWriter and verifier rerun successfully, with no tolerance change.
Run `dotnet run --file ops/VerifyTrigOracle.cs` from MathemaSharp; prerequisite is
mpmath 1.3.0 under `D:\Dev\BuildArtifacts\tools\mpmath-1.3.0` or SCIENCE_MPMATH_PATH.
No production API change. Full post-change gate passed 33/33 with `--no-images`:
`D:\Dev\BuildArtifacts\ecosystem-validation\20261101-232324`. No notebook output changed.
Other formats, pi-scaled/hyperbolic/root accuracy and builtin adoption remain pending.
Evidence: `D:\Dev\BuildArtifacts\validation\trig-oracle\report.json` and
`D:\Dev\BuildArtifacts\handoff\core-step1-trig-oracle`.

## Current complete pi-scaled trigonometric family

`SinPi`, `CosPi`, `TanPi`, `AsinPi`, `AcosPi` and `AtanPi` now have scalar and
span overloads with `ITrigonometricFunctions<T>`. Dedicated BCL methods are used,
not multiplication/division by rounded pi. Six IEEE formats verify exact analytic
anchors, special values, half-integers/pole neighbours, domain-boundary neighbours,
BCL bit parity, in-place, unchanged tails/inputs and pre-write overlap/length rejection.
Warmed double span calls allocate zero managed bytes on this runtime. Custom T may
allocate/throw without rollback; no new universal accuracy guarantee.
Release baseline: 632 passed (Core 325); after: 645 passed (Core 338), zero failures/skips.
Build: zero warnings/errors. Core preview.33 is source-only, not packaged.
Full-family post-change gate passed 33/33 with `--no-images`:
`D:\Dev\BuildArtifacts\ecosystem-validation\20261101-230539`.
Core/12 added only twelve generated pi-scaled declarations; code cells were unchanged.
Independent accuracy, complex shapes and builtin migration remain pending;
common-core step 1 is partial.
Evidence: `D:\Dev\BuildArtifacts\handoff\core-step1-pi-trig-family`.

## Current complete root-family continuation

`Cbrt`, `Hypot` and `RootN` now have scalar and span overloads with `IRootFunctions<T>`.
All forward BCL math in the original type. RootN preserves BCL degree-zero/negative
and extreme-int degree behaviour; no facade degree restriction. Hypot spans require
equal input lengths and validate destination overlap against both before writes.
Six IEEE formats verify scalar bit parity, special values, subnormals, degree extremes,
in-place, untouched tails/inputs and pre-write rejection. Warmed double calls allocate
zero managed bytes on this runtime. Custom T may throw without rollback.
Release baseline: 619 passed (Core 312); after: 632 passed (Core 325), zero failures/skips.
Build: zero warnings/errors. Core preview.32 is source-only. Independent accuracy,
complex shapes and builtin migration remain pending; common-core step 1 is partial.
Full-family ecosystem gate passed 33/33 with `--no-images`:
`D:\Dev\BuildArtifacts\ecosystem-validation\20261101-221816`.
Core/12 added only six generated root-family declarations; code cells were unchanged.
Evidence: `D:\Dev\BuildArtifacts\handoff\core-step1-roots-family`.

## Current binary Atan2 span continuation

`Atan2(y, x, destination)` requires equal-length read-only inputs, without broadcasting.
Its loop preserves scalar bits on six IEEE formats, including the signed-zero and
infinity cases in the 13-by-13 input matrix. Destination length and overlap with both
inputs are checked before writes. Exact in-place on either/both is supported;
shifted input-input overlap alone is safe with separate output. Only the written
output prefix participates in overlap checks; tails and separate inputs stay unchanged.
Warmed double calls allocate zero managed bytes on this runtime. Custom T may throw
without rollback. Release baseline: 612 passed (Core 305); after: 619 passed (Core 312),
zero failures/skips. Build: zero warnings/errors. Core preview.31 is source-only.
Post-change ecosystem gate passed 33/33 with `--no-images`:
`D:\Dev\BuildArtifacts\ecosystem-validation\20261101-213531`.
Core/12 added only the two generated Atan2 declarations; code cells were unchanged.
Independent accuracy and complex shapes remain pending; no builtin migration and
common-core step 1 remains partial.
Gate handoff: `D:\Dev\BuildArtifacts\handoff\core-step1-atan2-gate`.
Evidence: `D:\Dev\BuildArtifacts\handoff\core-step1-atan2-spans`.

## Current scalar Atan2 continuation

`GenericMath.Atan2(y, x)` forwards to `T.Atan2` without division or conversion.
The required BCL member is on `IFloatingPointIeee754<T>`, not the trigonometric
interface alone. Six IEEE formats verify argument order, four quadrants, signed-zero
axes/origin, infinities and NaN, including bit parity for a 13-by-13 input matrix.
Release baseline: 606 passed (Core 299); after: 612 passed (Core 305), zero failures/skips.
Build: zero warnings/errors. Core preview.30 is source-only, not packaged.
Binary span/complex shapes, independent accuracy and post-change ecosystem gate
remain pending. No language builtin migration; common-core step 1 remains partial.
Evidence: `D:\Dev\BuildArtifacts\handoff\core-step1-atan2-scalar`.

## Current inverse trigonometric span continuation

`Asin`, `Acos` and `Atan` now accept `ReadOnlySpan<T>` and `Span<T>`.
Loops preserve scalar bits on all six IEEE formats, including signed zero, domain
boundaries and adjacent samples, NaN and infinities. Exact in-place is supported;
short destinations and both shifted overlaps are rejected before writes. Input and
extra output elements remain unchanged; disjoint slices of shared storage work.
Warmed double calls allocate zero managed bytes on this runtime. Custom T may
allocate or throw, with no rollback of earlier writes. Release baseline: 599 passed
(Core 292); after: 606 passed (Core 299), zero failures/skips. Build: zero warnings/errors.
Core preview.29 is source-only. Post-change ecosystem gate passed 33/33 with
`--no-images`: `D:\Dev\BuildArtifacts\ecosystem-validation\20261101-204038`.
Core/12 added only six generated inverse-trigonometric declarations; code cells
were unchanged. Complex shapes and independent accuracy remain pending.
No builtin migration; step 1 remains partial.
Gate handoff: `D:\Dev\BuildArtifacts\handoff\core-step1-inverse-trig-gate`.
Evidence: `D:\Dev\BuildArtifacts\handoff\core-step1-inverse-trig-spans`.

## Current scalar inverse trigonometric continuation

`GenericMath.Asin`, `Acos` and `Atan` now use `ITrigonometricFunctions<T>`
without conversion to double. Asin/Acos have real domain [-1, 1] and return NaN
outside it; Atan accepts all real values and signed infinities. Six IEEE formats
verify signed zero, NaN, infinities, subnormals, ordinary values and adjacent
representable values on both sides of the domain boundaries. Tests compare BCL
bits on the current runtime, not independent mathematical accuracy. Release solution
baseline: 593 passed (Core 286); after: 599 passed (Core 292), zero failures/skips.
Build: zero warnings/errors. Core preview.28 is source-only, not packaged.
Span and complex overloads, independent accuracy and the post-change ecosystem gate
remain pending. No language builtin migration; common-core step 1 remains partial.
Evidence: `D:\Dev\BuildArtifacts\handoff\core-step1-inverse-trig-scalar`.

## Current logarithmic span continuation

`Log2`, `Log10` and `LogP1` now also accept `ReadOnlySpan<T>` and `Span<T>`.
Each loop calls its scalar facade, preserving LogP1 negative zero. Six IEEE formats
verify bit parity, domains, near-zero samples, in-place, input immutability and output
tails. Empty input is a no-op; short output and both shifted overlaps are rejected
before writes. Warmed double calls allocate zero managed bytes on this runtime;
custom T may allocate or throw without rollback. Core baseline 279 → 286 passed;
solution after 593 passed, zero failures/skips. Core preview.27 is source-only,
not packaged. Full ecosystem gate passed 33/33 with `--no-images` on rerun:
`D:\Dev\BuildArtifacts\ecosystem-validation\20261101-185621`. The first gate
(`20261101-184002`) failed in baseline: Core/12 exited 143 with no C# diagnostic.
The isolated notebook and full rerun passed without code changes; interruption cause
remains unknown, not a demonstrated fix. Core/12 added only six generated API lines.
Complex shapes and independent accuracy remain pending; no builtin migration,
step 1 remains partial.
Evidence: `D:\Dev\BuildArtifacts\handoff\core-step1-logarithmic-spans`.
The following sections record earlier verified tranches.

## Current scalar logarithmic variants

`Log2`, `Log10` and `LogP1` use `ILogarithmicFunctions<T>` without conversion.
Log2/Log10 forward directly; LogP1 returns zero inputs unchanged and forwards others
without forming 1+x. First tests exposed binary BCL LogP1(-0) returning +0; the
facade was corrected without weakening signed-zero assertions. Six IEEE formats
cover domains, special values, subnormals, near-zero and boundary-adjacent samples.
Core baseline 273 → 279 passed; solution after 586 passed, zero failures/skips.
Core preview.26 is source-only, not packaged. Span/complex shapes, independent
accuracy and post-change full gate remain pending; no language builtin migration.
Evidence: `D:\Dev\BuildArtifacts\handoff\core-step1-logarithmic-scalar`.
The following sections record earlier verified tranches; step 1 remains partial.

## Current exponential variant span continuation

`Exp2`, `Exp10` and `ExpM1` now also accept `ReadOnlySpan<T>` and `Span<T>`.
Each loop calls the scalar facade, including ExpM1's signed-zero correction.
Six IEEE formats verify scalar bit parity, in-place, input immutability, output tails,
empty inputs, short destinations and both partial-overlap directions before writes.
Warmed double calls allocate zero managed bytes on this runtime; custom T may
allocate or throw, with no rollback of earlier writes. Core baseline 266 → 273
passed; solution after 580 passed, zero failures/skips. Core preview.25 is source-only,
not packaged. Post-change ecosystem gate passed 33/33 with `--no-images`:
`D:\Dev\BuildArtifacts\ecosystem-validation\20261101-175059`. Core/12 added only
six generated exponential declarations; notebook code cells were unchanged.
Complex shapes and independent accuracy remain pending. No builtin migration;
step 1 remains partial.
Evidence: `D:\Dev\BuildArtifacts\handoff\core-step1-exponential-spans`.
The following sections record earlier verified tranches.

## Current scalar exponential variants

`Exp2`, `Exp10` and `ExpM1` now use `IExponentialFunctions<T>`. Exp2/Exp10 forward
directly; ExpM1 returns zero inputs unchanged and forwards all others. The first
new test run exposed loss of negative zero in the binary BCL ExpM1 implementations;
the facade was corrected, retaining the signed-zero assertion. No Exp(x)-1 rewrite.
Six formats cover special values, subnormals, near-zero and large finite samples.
Core baseline 260 → 266 passed; solution after 573 passed. Core preview.24 is
source-only, not packaged. Span/complex shapes, independent accuracy and post-change
full ecosystem gate remain pending; no language builtin migration.
Evidence: `D:\Dev\BuildArtifacts\handoff\core-step1-exponential-scalar`.
The following sections record earlier verified tranches.

## Current inverse hyperbolic span continuation

`Asinh`, `Acosh` and `Atanh` now also accept `ReadOnlySpan<T>` and `Span<T>`.
The loops preserve scalar bits on six IEEE formats, including domain boundaries
and their adjacent values. Exact in-place is supported; partial overlaps in both
directions and short destinations are rejected before writes. Empty input is a
no-op; extra output elements and input storage remain unchanged. Warmed double
calls allocate zero managed bytes on this runtime; custom T may allocate or throw.
Core baseline 253 → 260 passed; solution after 567 passed, zero failures/skips.
Core preview.23 is source-only, not packaged. Post-change ecosystem gate passed
33/33 with `--no-images`: `D:\Dev\BuildArtifacts\ecosystem-validation\20261101-172318`.
Only six generated inverse-hyperbolic declarations changed in Core/12; code cells
were unchanged. Independent accuracy and complex shapes remain pending;
step 1 remains partial.
Evidence: `D:\Dev\BuildArtifacts\handoff\core-step1-inverse-hyperbolic-spans`.
The following sections record earlier verified tranches.

## Current inverse hyperbolic scalar continuation

`GenericMath.Asinh<T>`, `Acosh<T>` and `Atanh<T>` directly forward to the BCL with
`IHyperbolicFunctions<T>` constraints. No conversion or language builtin change.
Six IEEE formats verify signed zeros, NaN, infinities, subnormals, domain boundaries
and adjacent representable values. Acosh rejects x < 1 with NaN; Atanh returns
signed infinities at ±1 and NaN outside [-1, 1], as tested on this runtime.
Core baseline 247 → 253 passed; solution after 560 passed. Core preview.22 is
source-only, not packaged. Inverse spans, complex shapes, independent accuracy and
the post-change full ecosystem gate remain pending; step 1 remains partial.
Evidence: `D:\Dev\BuildArtifacts\handoff\core-step1-inverse-hyperbolic`.
The following sections record earlier verified tranches.

## Current hyperbolic span continuation

`Sinh`, `Cosh` and `Tanh` now also accept `ReadOnlySpan<T>` and `Span<T>`.
They reuse destination validation: exact in-place is supported; short output and
partial overlap in either direction are rejected before writes. Empty input is a
no-op; extra output elements are preserved. Six IEEE formats match scalar bits,
including signed zeros, nonfinite values, subnormals and finite overflow samples.
Warmed double calls allocated zero managed bytes on the tested runtime; custom T
may allocate or throw, and element failures do not roll back earlier writes.
Core baseline 240 → 247 passed; solution after 554 passed. Core preview.21 is
source-only, not packaged. Post-change full ecosystem gate passed 33/33 with
`--no-images`: `D:\Dev\BuildArtifacts\ecosystem-validation\20261101-165215`.
Only six generated API declarations changed in Core/12; code cells stayed unchanged.
Independent accuracy and complex shapes remain pending. The following scalar section
is historical evidence; step 1 is not complete.
Logs: `D:\Dev\BuildArtifacts\handoff\core-step1-hyperbolic-spans`.

## Common-core continuation: scalar hyperbolic functions

`GenericMath.Sinh<T>`, `Cosh<T>` and `Tanh<T>` are direct BCL fast-profile forwards
with `IHyperbolicFunctions<T>` constraints. No language builtin has been switched.
Six IEEE formats are tested for signed zeros, NaN, infinities, subnormals and finite
samples (including overflow), with bit parity against T's BCL implementation.
Core baseline: 234 passed; after: 240 passed. Solution after: 547 passed.
The independent hyperbolic accuracy corpus, span/complex shapes and post-change
full ecosystem gate remain pending. Core source version is preview.20; no package
was produced. Evidence: `D:\Dev\BuildArtifacts\handoff\core-step1-hyperbolic-resume`.


## Installation

MathemaSharp is a set of **libraries** plus the global tool **`mathema`**. Requires the **.NET 11 SDK**.

```powershell
dotnet add package MathemaSharp.Core          --source D:\Dev\NuGetLocalFeed --prerelease
dotnet add package MathemaSharp.LinearAlgebra --source D:\Dev\NuGetLocalFeed --prerelease
dotnet add package MathemaSharp.TimeSeries    --source D:\Dev\NuGetLocalFeed --prerelease
dotnet add package MathemaSharp.Quantum       --source D:\Dev\NuGetLocalFeed --prerelease
dotnet add package NDSharp.Mathema       --source D:\Dev\NuGetLocalFeed --prerelease   # bridge to NDArray
```

### The `mathema` tool

```powershell
dotnet tool install --global MathemaSharp.Cli --add-source D:\Dev\NuGetLocalFeed --prerelease
mathema stats data.csv --column v
mathema acf data.csv --column v --lags 12
mathema diff data.csv --column v --lag 1
mathema forecast data.csv --column v --method ses --horizon 6    # naive | mean | drift | seasonal-naive | ses
mathema selftest
```

It reads one numeric column of a CSV (empty and non-numeric cells are skipped). Exit codes: 0 ok, 1 unknown command, 2 usage or
input error. Build and test from source: `dotnet test src/tests/MathemaSharp.Cli.Tests`.

This repository also holds the **ecosystem gate**, which validates the whole suite:

```powershell
dotnet run --file ops/ValidateEcosystem.cs -- --no-images    # 32 steps plus skip-report, over 10 minutes
```

Notebooks run in JupyterSharp: install the tool with `D:\Dev\Science\ScienceSharp\Install-Suite.ps1 -Tools`, or the gate uses the
CLI built from source. The remaining sections are the day-to-day instructions and a dated record of the verification tranches (translated from Italian on 2026-10-30; where they mention JupyterNet, that tool has since been removed from the suite and replaced by JupyterSharp).

## Reviewing the current delivery

Start with `ScienceSharp/docs/language-common-core/README.md` and
`D:\Dev\BuildArtifacts\handoff\20261101-133221-authorized-final-consolidation\REPORT.md`.
Consolidation gate: ecosystem-validation/20261101-133722, 33/33 with no images.
Repeat `dotnet run --file ops/ValidateEcosystem.cs -- --no-images` from this repository.
The pending PySharp fix is now reviewed and committed as 9765f45; exact final source
heads, patches and committed-source acceptance rerun are in the bundle. Source-only
SDK/feed prerequisites remain; this is not a package or fresh-machine release.

## C#/F# interoperability corpus

Requires .NET11SDK withits F# compiler/runtime assembly. FromMathemaSharp run:

```powershell
dotnet test src/tests/CommonCore.Language.Tests -c Release
```

Thetest builds theF# runner andcompares624 rows againstC#. Manualrunner:
`dotnet run --project src/tools/CommonCore.FSharp -c Release` (prints corpus).
No F# globaltool/package installed. Same-runtime bitparity doesnot certify independent
numericalaccuracy,otherOS orall language semantics.

## Recomputed derived constants from source

On `agent/core-derived-physical-constants`, use Get<T> with"molar gas constant",
"Faraday constant" or"reduced Planck constant";binary64facades MolarGas/Faraday/
ReducedPlanck available. Definition.Formula statesinputs;GeneratedPrecisionDigits100
marks finitehbar approximation. R/F areexactterminating generateddecimalproducts.
GenerateSiConstants.py now requires pinnedexternalmpmath1.3.0;no installedpackageupdated.

## Measured constants from source

On `agent/core-measured-constants`, use
`PhysicalConstants.Get<double>("vacuum mag. permeability")` andread Value,
StandardUncertainty andDefinition.Status/SourceEdition. G andalpha have source names
"Newtonian constant of gravitation" and"fine-structure constant". Binary64facades
GravitationalConstant,FineStructure,VacuumPermeability expose values only;useGet for
uncertainty. Measureduncertainty underflow/nonfinite representation is rejected.
Same sourcegenerator,no installedpackageupdate.

## SI defining constants from source

On `agent/core-si-defining-constants`, call
`PhysicalConstants.Get<Decimal128>("Planck constant")` (System.Numerics) and inspect
Value,StandardUncertainty,Definition.Unit/Dimensions/SourceEdition/SourceSha256.
Use PhysicalConstants.SpeedOfLight,Planck,Boltzmann,ElementaryCharge,Avogadro,
CesiumFrequency,LuminousEfficacy for binary64 facades. ExactSi describes source,
not exact representation in T. Half overflow/zero underflow rejected explicitly.
Regenerate with `python ops/GenerateSiConstants.py` after ImportCodata supplies the
verified raw snapshot andstructured JSON. No measured catalog or package produced.

## Coherent SI dimensions from source

On `agent/core-step1-si-dimensions`, use `SiUnitDimensions.Parse("J T^-1")`
or TryParse with an explicit success check. Access Metres/Kilograms/Seconds/Amperes/
Kelvins/Moles/Candelas. Empty text is dimensionless;unsupported MeV/u/MHz andslash/
parenthesis syntax returnfalse or throw. No scale conversion is performed.
Run `dotnet run --file ops/VerifySiDimensions.cs` from MathemaSharp for a coverage
report under BuildArtifacts/validation/si-dimensions. No installed package updated.

## Importing the physical source table

From MathemaSharp run `dotnet run --file ops/ImportCodata.cs`. It imports only the
pinned CODATA2022 bytes; a checksum change fails instead of silently updating.
Raw source is retained under BuildArtifacts/sources/nist-codata; generated structured
source is ops/data/codata2022.json. Never edit generated data manually.
CodataParser.Parse(text,edition) retains exact/truncated flags and printed units;
normalized truncated values are approximations,not exact SI values. No physical
Value<T>()/unit conversion API is supplied in this tranche.

## Mathematical metadata from source

On `agent/core-step1-constant-metadata`, use `MathematicalConstants.Get("Pi")`
or enumerate `.Definitions`. ID lookup is exact/case-sensitive; unknown ID throws
KeyNotFoundException. Read `.Symbol`, `.Status`, `.DecimalValue`, `.UnitExponents`,
`.Source` and `.SignificantDigits`; call `.Value<double>()` for invariant conversion.
All entries dimensionless mathematical definitions;physical/CODATA names are absent.
Collection/definitions are not mutable. Generated files must be regenerated,not edited.

## Remaining mathematical values from source

On `agent/core-step1-special-math-constants`, use `MathConstants<double>.EulerGamma`,
`.GoldenRatio`, `.Catalan` or `.Apery`. Same generated100-digit data/pinned external
mpmath workflow; six IEEE types verified. No installed package or physical catalog.

## Base-logarithm constants from source

On `agent/core-step1-log-base-constants`, use `MathConstants<double>.Sqrt3`,
`.Log2E` or `.Log10E`; latter values are logarithms of e in base2/base10.
Same pinned external generator and Core source reference; no package updated.

## Root/logarithm constants from source

On `agent/core-step1-derived-math-constants`, use `MathConstants<double>.Sqrt2`,
`.Ln2` or `.Ln10`. Natural logarithms, dimensionless values; six IEEE formats tested.
Same generator/pinned external mpmath prerequisite as Pi/Tau/E. Do not edit generated
source or fixture. No installed package updated.

## Mathematical constants from source

On `agent/core-step1-math-constants`, use `MathConstants<double>.Pi`, `.Tau` or `.E`
with the Core source reference. Six IEEE formats are verified; values are parsed
once from generated100-digit strings. No package availability is implied.
Regenerate with `python ops/GenerateMathConstants.py`. Requires mpmath1.3.0 under
`D:\Dev\BuildArtifacts\tools\mpmath-1.3.0` or SCIENCE_MPMATH_PATH; do not edit generated
C# or JSON by hand. Normal .NET builds/tests use committed data without Python.

## Integral rounding spans from source

On `agent/core-step1-integral-spans`, use `GenericMath.Floor<double>(input, output)`,
`Ceiling` or `Truncate` with Core source. Exact in-place allowed, shifted overlap
rejected before writes, output tail untouched; empty input is a no-op. Results stay
in T and match scalar calls. No installed package was updated.

## Rounding spans from source

On `agent/core-step1-round-spans`, call `GenericMath.Round<double>(input, output,
RoundingMode.HalfToEven)` or add `digits` before the mode. Policies are mandatory.
Exact in-place allowed, shifted overlap rejected, tail untouched. Empty input still
validates policy and probes digit rounding on Zero. Digit limits follow T; oversized
positive digits may return unchanged IEEE values rather than throwing. No package.

## Elementary spans from source

On `agent/core-step1-elementary-spans`, call `GenericMath.Sqrt<double>(input, output)`,
`Exp` or `Log` with the same Core source reference. Exact in-place is allowed;
shifted overlaps and short destinations throw before writes, output tail untouched.
Results match scalar operations, including IEEE domain NaNs. No package produced.

## Trigonometric spans from source

On `agent/core-step1-trig-spans`, reference Core source and call
`GenericMath.Sin<double>(input, destination)` (likewise Cos/Tan). Destination must
be at least input length; its tail remains untouched. Exact same-buffer in-place
is supported; shifted overlaps throw before writing. Empty input is a no-op.
The facade uses scalar operations and allocates no buffers. No updated package.

## Independent double accuracy check

Requires Python with its standard-library decimal module; no package installation.
From MathemaSharp run `dotnet run --file ops/VerifyDoubleOracle.cs` to regenerate the
fixture and measure 40 Sqrt/Exp/Log cases. JSON report is written to
`D:\Dev\BuildArtifacts\validation\double-oracle\report.json` and the run is logged.
The fixture is generated, never manually edited. Normal Core tests use the committed
fixture without Python. Current corpus passes at maximum 0 ULP; test acceptance is
1 ULP and does not certify every input or platform. No trig/other-type reference claim.

## Scalar roots, exponentials and logarithms from source

On `agent/core-step1-elementary-forwards`, reference the Core source project and
use `GenericMath.Sqrt(4.0)` (2), `GenericMath.Exp(0.0)` (1), or
`GenericMath.Log(1.0)` (0). Computation stays in T. In tested IEEE formats negative
root/log inputs return NaN; log of signed zero is negative infinity. The facade
does not impose language-specific exceptions or complex conversion. No new package.

## Scalar trigonometry from source

On `agent/core-step1-trig-forwards`, reference the Core source project and call
`GenericMath.Sin(0.25)`, `GenericMath.Cos(0.25)` or `GenericMath.Tan(0.25)`.
Inputs are radians and computations remain in T. Six IEEE formats are tested;
BCL decimal is not claimed to implement trigonometric interfaces. No new package
was produced. This is not a cross-language or cross-platform accuracy guarantee.

## Scalar integral parts from source

The same source Core reference exposes `GenericMath.Floor(-2.5)` (−3),
`GenericMath.Ceiling(-2.5)` (−2) and `GenericMath.Truncate(-2.5)` (−2).
The result stays in T, with no conversion through double. IEEE signed zero and
non-finite values follow the BCL contract; tests cover the seven supported formats.
No new installed package or language builtin is implied.

## Scalar rounding from the source branch

Reference `src/libs/MathemaSharp.Core/MathemaSharp.Core.csproj` on
`agent/core-step1-round-scalar`; the new source API has not been packaged.

```csharp
using MathemaSharp;
var even = GenericMath.Round(2.5, RoundingMode.HalfToEven); // 2
var away = GenericMath.Round(2.5, RoundingMode.HalfAwayFromZero); // 3
var digits = GenericMath.Round(1.25, 1, RoundingMode.HalfToEven); // 1.2
```

Every call requires a mode. Digit ranges and scaling behaviour follow the BCL
implementation for T; negative digits are not supported by this new facade.
Run `dotnet test src/tests/MathemaSharp.Core.Tests -c Release` to verify this tranche.
This does not replace Python/MATLAB round or provide ReproducibleMath.

## Full baseline after NDSharp sampler and bands

`dotnet run --file ops/ValidateEcosystem.cs -- --no-images` rerun after RectilinearFieldSampler and ContourBands: D:\Dev\BuildArtifacts\ecosystem-validation\20261028-215324, 31/31 steps exit 0. Build/test/audit, package/source kernel paths, real notebook, UI/browser and complete numerical selftest, no check skipped.
No new screenshot/review image file; functional PNG outputs remain embedded in the notebook, QA raster run in memory. Only JSON in the *no-images folders, recent evidence archived. Known build warnings and suspended tests remain declared. It prevails over the previous targeted notes; not a complete migration of NDSharp.Plot nor a release.

## Filled contour bands — shared selection

ContourBands keeps NDSharp's inclusive lookup: an exact inner level goes to the last matching band, final limit included, external/NaN/infinity values without a band. Finite non-decreasing levels (duplicates allowed), snapshot copy; a single level contains no bands. Midpoint/full-range normalised with the original arithmetic, not reassociated.
Palette/alpha/bitmap/Skia remain NDSharp. Targeted build and tests PlotSharp227/227, ND19/19 passed; kernel source rebuilt and real lines/bands320×240 notebook rechecked, no review image file. DLL metadata requires ContourBands. Pre-existing kernel warnings visible; not a new full gate/release.

## Physical sampler of filled contours — targeted verification

PlotSharp's RectilinearFieldSampler shares the old NDSharp Sample, with binary search and four-term arithmetic. The 81 queries frozen before the change coincide exactly, including stops/ULP and extrapolation. NDSharp DrawFilled keeps bands, palette/alpha and Skia; no change to the Navier uniform RGB sampler.
Finite strictly increasing axes min2×2, consistent row-major data and copied snapshot; NaN/Infinity in the data propagate to the caller. Finite query coordinates, without new clamping. Inputs/mutations not validated before are not guaranteed compatible; linear contours separately keep the support for descending axes.
Build/test: PlotSharp211/211, NDSharp.Plot19/19. Kernel source-plots rebuilt and real contour notebook verified with two embedded PNGs320×240, no review image file. DLL metadata includes the new sampler. Pre-existing kernel warnings not suppressed; not a new full gate/release.

## NDSharp contour in the real kernel and current complete baseline

```sh
dotnet run --file ops/BuildPySharpKernel.cs -- --source-plots
dotnet run --file ops/RunNDSharpContourNotebook.cs
dotnet run --file ops/ValidateEcosystem.cs -- --no-images
```

The Matplotlib binding keeps the default preview package; ScienceUseSourcePlots=true enables only the NDSharp.Plot source reference. Separate kernel in D:/Dev/BuildArtifacts/PySharp/kernel-source-plots; default in the kernel unchanged. The runner verifies DLL metadata (PlotSharp reference and RectilinearContours type), clears the outputs and starts the real JupyterNet/PySharp plugin on .NET11.
Notebook: notebooks/NDSharp/pysharp/02-contours-kernel.ipynb, not a JupyterSharp pilot. Lines+bands produce two embedded PNGs320×240, verified without saving them as review image files. Report: ops/validation/ndsharp-contour-notebook/report.json; saved-output tests and opt-in source policy distinct from the real execution.
Last gate after these changes: D:\Dev\BuildArtifacts\ecosystem-validation\20261028-203820, 31/31 exit0. Pre-existing warnings of the PySharp projects remain declared; no suppression/release. Not a CPython pixel proof, native JupyterSharp or complete migration of the family.

## NDSharp.Plot: effective migration of linear contours

The DrawLines geometry now delegates to PlotSharp.RectilinearContours/ContourKernel. Physical/non-uniform X/Y coordinates, edge direction, pairing and skip of the non-finite corner sum preserved. Extreme levels/AutoLevels, paint/styles/Skia, Axes and contourf remain ND. The previous index-based kernel uses the same engine with its own convention, without changing the defaults.
Targeted build and tests: NDSharp.Plot18/18, PlotSharp204/204, no review images. Updated report: ops/inventory/ndsharp-plot-contract.json, LineContourGeometryDelegated=true and FamilyMigrationComplete=false. New ProjectReference, no complete migration or published preview; reconfirmation of the full gate/notebook and distribution of the DLLs still missing.

## NDSharp.Plot: inventory and baseline, not migration

`dotnet run --file ops/InventoryNDSharpPlot.cs` (after building the NDSharp.Plot tests) records dependencies/hashes and reruns the targeted tests without images. Report/log: ops/inventory/ndsharp-plot-contract.json and ndsharp-plot-tests.log.
Active source NDSharp/src/NDSharp.Plot, net11.0, NDSharp + SkiaSharp/native assets 3.119.0 and DejaVu fonts. Only the linear contour geometry is a candidate; Xs/Ys are non-uniform physical coordinates, extreme levels not drawn, non-finite cells skipped. AutoLevels/Ticks, banded contourf and Figure/Axes/PNG/styles remain separate.
Four new in-memory baseline tests: physical coordinates, NaN-cell skip, endpoint suppression, filled bands. Build and suite18/18 passed. Production renderers and dependencies not modified, no adoption declared, no full gate or publication.

## Current complete baseline, without review images

`dotnet run --file ops/ValidateEcosystem.cs -- --no-images` was rerun after the complete delegation of the FieldPlot renderer. Report: D:\Dev\BuildArtifacts\ecosystem-validation\20261028-185732, 29/29 steps exit 0. Build/test, audit, notebooks/pilots, CLI/Web, UI/mobile/cancellation, numerical selftest, in-memory raster and browser verified in sequence; no check skipped.
No new review image/screenshot, only JSON in the *no-images folders and seven recent reports archived with the logs. Notebook outputs updated as expected, previous images not regenerated. This baseline prevails over the targeted notes further on; it does not certify all the accessibility, every input/consumer or the distribution.

## FieldPlot: shared SVG assembly

Charts.NodeFieldPlot/NodeFieldOptions assemble the node raster fields using shared layout, limits, RGB palette, sampler/PNG, contour, vectors and colorbar. Navier FieldPlot keeps the options type/signature and translates in a facade; unused private rendering helpers removed. Cell-based Heatmap remains a distinct renderer.
Before the change four structural outputs (gradient, contour, vectors, obstacle) were frozen with decoded RGB hashes: only GUIDs and PNG payload normalised in the comparison, not in the real output. Markup and pixels coincide; previous fixtures remain green. Overlays now require the same shape as the field, contour count0–32 and finite non-negative obstacles: out-of-contract inputs not promised compatible.
Build/suite PlotSharp198/198, Web Release/quadro/smoke --no-images rechecked. Zero images, not a new full gate/publication. Scenario/UI/numerics remain in the consumers; not a universal RGBA/Figure-Axes backend and D02 not yet certified complete.

## Shared node frame and projection

NodeFieldLayout centralises Navier margins/proportions, the historical Math.Round of the height, colorbar position and X/Y projection (row zero at the bottom). It does not replace the Heatmap cell-centre map. Finite indices outside the grid are extrapolated as before, not clipped; non-finite/overflow indices rejected.
Create requires at least2×2/max100000 nodes, width1–10000 and projected height1–10000. Proportions that collapse to zero now fail before the raster. FieldPlot keeps assembly/styles/header, uses the layout for frame and contour.
Build and PlotSharp suite 192/192 passed, including even rounding, rectangular proportions, corners/fractional indices and previous fixtures. Web Release/quadro/smoke --no-images rechecked, zero images. Not a new full gate/publication: the last complete baseline remains earlier than these extractions.

## Compatible gradient colorbar

GradientColorbar.Render shares the Navier fragment: 11 RGB samples, 3 ticks, bottom→top gradient, rotated label with legacy integer half height, previous escaping and geometry. FieldPlot keeps the positioning; the 128-stripe Heatmap colorbar does not change.
Three markups frozen before the change (normalised only for random ids) coincide, including the odd-height case. New colour callback requires #RRGGBB; finite and ordered limits/projections. Build/suite PlotSharp 178/178 passed; Web Release/quadro/smoke --no-images rechecked, zero images.
Not a new full gate or publication; overall frame and contour projection still local. Not a proof of equivalence for inputs not validated before or of the visuals on all browsers.

## Compatible arrows on node grids

NodeVectorOverlay.PathData centralises the Navier geometry: normalisation to the global maximum (floor 1e-12), stride/2 offset, relative threshold 0.02, node projection with inverted Y and open heads. It does not modify the Heatmap quiver (cells/physical coordinates/filled heads). SVG style and field frame remain Navier's.
Four FieldPlot paths frozen before the migration cover rectangle, four directions, zero and threshold. Shared validation requires U/V of the same shape, min2×2/max100k, finite values ±1e12, positive stride and valid projection. Inputs not validated before are not guaranteed compatible; legacy arrows not clipped at the edges.
Build/suite PlotSharp 168/168 passed; Web Release/quadro smoke and adoption --no-images rechecked, including geometry in the pressure report. Zero images, not a new full gate/publication. Colorbar rendering and contour projection remain local.

## Field colour limits — shared legacy selection

FieldColorLimits.Resolve centralises min/max, truncated-index percentiles, symmetry and legacy fallback: if the range is <1e-12, max=min+1. NaNs ignored in the statistics; an all-NaN field requires both limits explicit. It does not replace ColorScale's constant policy (centre 0.5).
Resolve contract: 1–100000 samples, finite ±1e12 or NaN, finite clipping in [0,0.5], input limits finite ±1e12 and ordered. The legacy expansion can exceed the input edge by 1. The directly built record/NormalizeLegacy keeps the caller's arithmetic, including a zero denominator; it does not have the Resolve guards.
Eight fixtures read from the FieldPlot colorbar labels before the change, plus edge cases; build and PlotSharp suite 154/154 passed. Web Release/quadro/smoke adoption --no-images rechecked. Zero images and no full gate or publication; layout/projection, colorbar rendering and arrows local.

## Shared bilinear RGB sampling

BilinearRgbSampler prepares RGB8/filter-0 scanlines from a node field (minimum 2×2), with row zero at the bottom and top-down output. The colour callback receives the interpolated value; masks receive sample-index coordinates and require an explicit colour. The legacy arithmetic order and the pixel-centre coordinates are preserved.
Navier FieldToPng delegates sampling/encoding, keeping signature, normalisation and ColorMap policy. The three frozen PNG references continue to coincide on scanlines/dimensions and compressed hashes on the recorded platform. New tests on centre, orientation, masks/callback, unchanged inputs and invalid shapes: build and PlotSharp suite 138/138 passed.
Web Release/quadro smoke rechecked, zero images. Normalisation, projection/colorbar/arrows remain local; not a universal raster or a new full gate/publication.

## RGB8 PNG: shared encoder, not a complete raster

PlotSharp's RgbPngEncoder encodes top-down RGB8 scanlines with filter 0, positive dimensions/lengths verified and immutable static CRC. Navier FieldToPng keeps bilinear sampling, masks, palette/normalisation and signature, delegating only the PNG bytes. No new support for alpha, other filters or Figure/Axes rendering.
Before the migration three small fields (gradient, diverging, masked) were frozen in ops/compatibility/png-baseline.json, as scanline hex/hash, not image files. The tests always compare pixels/dimensions/CRC; the compressed hash is compared only on the recorded runtime/OS, because ZLib can vary between platforms. Invalid inputs and concurrency covered.
Build and PlotSharp suite 127/127 passed; Web Release, quadro and adoption smoke --no-images rechecked. No review image and no full gate or publication. The previous 29-step complete baseline must be reconfirmed before attributing it to the current code.

## Shared RGB palettes — byte compatibility verified

PlotSharp's ColorPalette now centralises RGB and truncation with immutable presets: CompactSequential (4 stops, PlotSharp default), Sequential (8, Navier) and Diverging (9). The interval calculations remain explicit to preserve the historical bytes; the palettes were not substituted for one another. Navier ColorMap is a facade with legacy policy NaN→first colour and infinity→extreme; the shared/default PlotSharp API rejects non-finite values.
Before the change 323 inputs (dense grid, adjacent stops/ULP, colorbar samples) were frozen in ops/compatibility/palette-baseline.json, with hashes of the previous sources. The tests copy the fixture, they do not regenerate it. CapturePaletteBaseline keeps the existing file; pre-migration extension allowed only if the legacy hashes still match.
Build and PlotSharp suite 117/117 passed, all three palettes match the references; Web Release and quadro smoke rechecked, zero images. PNG, field normalisation, colorbar/projection/arrows remain local. New source-build API only: not a new full gate nor publication.

## NavierStokes contour: shared geometry, targeted verification

NavierStokes MarchingSquares now delegates to PlotSharp keeping the tuple signature, sample coordinates and fixed pairing of the saddle cases. The compatible mode keeps the null segments at the vertices exactly on the level; PlotSharp's historical default continues to eliminate them. NavierStokes SVG projection, PNG, colorbar and arrows remain local.
Shared contract: non-empty field, max 100000 samples, finite values/level within ±1e12. The current UI grids fall within the contract; inputs not validated/unbounded before are not guaranteed compatible. The core buffers the segments of each level; it is not a promise of streaming/performance equal to the old iterator.
Targeted PlotSharp build/tests: 109/109; Web Release built and --quadro rechecked with two cycles, exit 0, no image. Not a new full gate or numerical convergence benchmark. New overload source-build only, no publication.

## Full verification without new review images

```sh
dotnet run --file ops/ValidateEcosystem.cs -- --no-images
```

Recommended mode to reduce visual artifacts: all 29 steps run, no verification skipped. The PNGs are rasterised/encoded and checked in memory; screenshots and SVG/PNG files of the three visual tools are not saved. The JSON reports and the updated notebook outputs remain. The previous images are neither deleted nor presented as regenerated; any temporary files used by the tests are not disabled.
The tools RasterizeNotebookEvidence, VerifyBrowserCharts and VerifyNavierAdoption also accept --no-images directly. Separate reports in ops/validation/*no-images; without the flag the legacy saving behaviour remains. The gate verifies GeneratedUtc within the real window of the step and a consistent SaveImages, then copies seven JSON reports into its own timestamped archive. An obsolete/malformed report or a different policy fails the step.
Last complete verification: D:\Dev\BuildArtifacts\ecosystem-validation\20261028-150530, 29/29 exit 0. Operational suite verified separately: 66/66, with tests on mode and freshness. It is not a new manual visual review nor a release.

## Targeted contrast of the Web texts

The --mobile check now also measures supporting/accent HTML texts (.hint, .eyebrow, .card .tag, brand and footer with direct text), using CSS colours and composited solid backgrounds. The initial measurements of the accents were 4.05–4.30:1; the muted texts did not reach 4.5:1. Two Web tokens were darkened: --accent #2467ba and --ink-3 #6b6a65. SVG series and calculations unchanged.
Web Release build and --mobile passed: 17 samples across home/pipe/wind, min about 4.97:1; layout/texts/sizes/keyboard/calculations still green. Desktop rechecked. Seven new cases on the sRGB contrast calculation bring the operational suite to 50/50. No image, report in ops/validation/navier-mobile-smoke.
It is not a full WCAG audit, of all texts/SVGs, of devices or of the buttons in every state: backgrounds with images/gradients and group opacity not supported are flagged, not ignored. Future 29-step gate unchanged, full gate not rerun.

## Narrow controls and keyboard — current verification

The --mobile command also verifies the height of inputs/selects (44 px criterion) and a native keyboard update of the Wind range. The initial minimum measurement was 16 px; below 600 px the Web app's CSS brings input/select to min-height 44 px and adds a visible focus.
After Web Release build, test passed at 360×800: pipe 5 controls and wind 3, minimum 44 px, document 360 px, SVG texts min 11 px. Right arrow: 180→181 km/h and force 1926→1948 N, focus indicator verified through DOM/style. Desktop rechecked, no image.
Eight new cases of the height criterion: operational suite 43/43, build successful. Report/log in ops/validation/navier-mobile-smoke. Element height and keyboard do not certify real hit-testing/touch, contrast or full accessibility; mobile simulations not tested. Future 29-step gate unchanged, full gate not rerun.

## Charts on a narrow viewport: texts and scrolling

The --mobile check now measures SVG texts through CSS font and the getScreenCTM matrix, with a test threshold of 10 effective px. The initial measurement was about 5.85 px; the NavierStokes Web now keeps the chart's native width below 600 px and scrolls only the box. The Chart component is a named, focusable region, with a focus indicator.
After Web Release build, `dotnet run --file ops/VerifyNavierWeb.cs -- --mobile` passed: home/pipe/wind at 360×800, document 360 px, SVG texts minimum 11 px, keyboard right arrow and end edge reachable in the three charts. No image; desktop rechecked. Validator of the text criterion: eight new cases, operational suite 35/35 passed.
Report/log: ops/validation/navier-mobile-smoke. The pixel threshold does not certify all the readability/accessibility, contrast, screen readers or touch. Mobile simulations not verified. Future gate remains 29 steps, full gate not rerun; no change to the data or the PlotSharp core.

## Narrow viewport: targeted check, without images

`dotnet run --file ops/VerifyNavierWeb.cs -- --mobile` (Web already built in Release, Edge installed). Tests home/pipe/wind at 360×800: document width, horizontal limits of the controls/panels/charts and update of the calculations. It does not start simulations. --mobile mode alternative to --quadro/--fischio, separate report in ops/validation/navier-mobile-smoke. Server/browser closed at the end.
Test passed without CSS changes: document 360 px in all the pages, 5 pipe and 3 wind controls within the limits. Eight xUnit cases for the limits validator (1 px tolerance), operational suite 27/27 green. Desktop pipe/wind path rechecked.
Zero screenshots by default, optional --screenshot saves a single image. It does not certify a real phone, touch, readability of the SVG texts, simulation pages or deployment. Gate extended to 29 planned steps and compiled, full gate not rerun.

## Whistle: targeted start/stop, without images

`dotnet run --file ops/VerifyNavierWeb.cs -- --fischio` (after Web Release build, Edge installed). LBM UI grid 140×50; two cycles with real progress, controls locked during the simulation, stop and controls restored. Separate report: ops/validation/navier-fischio-smoke. Temporary server/browser closed at the end.
The --quadro command remains compatible and was rechecked. The two modes are alternative; optional --screenshot produces a single image, none by default. Two new LBM cancellation/resumption cases bring the PlotSharp suite to 98/98 passed. The gate now plans 28 steps and is compiled, but was not completely rerun in this tranche.
It does not verify periodicity, measured frequency/Strouhal, convergence, accuracy, mobile or deployment.

## Quadro: targeted start/stop, without images

```sh
dotnet run --file ops/VerifyNavierWeb.cs -- --quadro
```

Requires NavierStokes.Web already built in Release and Microsoft Edge. Starts a temporary server on loopback, verifies interactivity, selects grid 31 and observes two cycles with effective progress, locking of the parameters during the simulation, stop and restoration of the controls. No benchmark or wait for convergence. Separate report/log: ops/validation/navier-quadro-smoke. Server and browser closed at the end.
Zero images by default; optional `--screenshot` saves a single image. The previous check without --quadro remains pipe/wind and was rerun. Two new core tests on cancellation/resumption: PlotSharp suite 96/96 passed. Gate extended to 27 planned steps but not completely rerun in this tranche; the 25-step complete baseline is distinct. Whistle, mobile and deployment remain open.

## Targeted Web verification, without images by default

After a Release build of NavierStokes.Web, from MathemaSharp:

```sh
dotnet run --file ops/VerifyNavierWeb.cs
```

Starts Kestrel on loopback with a temporary port and an isolated Edge, navigates from the home to pipe/wind and sends input events to the real ranges. Verifies doubling of length/pressure, quadratic speed/force and linear area/force with tolerances for the UI roundings; checks shared SVGs, Blazor and browser errors. Server and browser are closed at the end of the test. Report/log: ops/validation/navier-web-smoke. Numeric parsers covered by 13 new xUnit cases (operational suite total 19).
No screenshot by default; `--screenshot` produces at most one image of the wind page. The check is added to the gate (26 planned steps), but the last complete verification remains the 25-step one: this tranche was verified with targeted build/tests and the live tool, not with a new full gate.
Scope: desktop home/pipe/wind, not quadro/whistle simulations, mobile, editorial content or deployment.

## NavierStokes adoption and app inventory

`dotnet run --file ops/VerifyNavierAdoption.cs` generates three real NavierStokes linear reports on smoke fixtures, XML, Edge screenshots and a report in ops/visual/navier. Requires the checkout `articoli/2026.10 NavierStokes` and Edge installed. It does not measure regime accuracy and does not certify the Web UI.
NavierStokes.Core delegates line/scatter to PlotSharp through a facade; fields/PNG/contour remain local. Gate extended: CLI and Web build, complete original numerical selftest and report smoke. Total: 25 steps. The physical selftest is more expensive than the notebook checks alone.
The MathemaSharp apps had no local renderers in the inspected .cs/.razor sources (Lab: 2 files, Docs: 11): no superfluous graphics dependency added. Lab is a numerical console; Docs is a Markdown/asset viewer. Lexical inventory, not a certification of every external asset. Source-build only, no publication.

## Application scenarios — current state

After a Release build of MathemaSharp and PlotSharp:

```sh
dotnet run --file ops/RunMigratedCoreNotebook.cs -- --id cold-storage
dotnet run --file ops/RunMigratedCoreNotebook.cs -- --id solar
```

The manifest covers eight notebooks, 43 SVGs. Cold-storage warehouse: 3 SVGs, required gap, one KPI group and two textual answers; photovoltaic: 2 SVGs, one KPI group and two answers. `expectedKpi`/`expectedQuotes` are verified by the runner and by the tests through the semantic classes mathema-kpi/mathema-quote (styles and texts unchanged).
The browser verifies 43 individual SVGs and assembles the HTML outputs of the two scenarios: five tiles per dashboard, two non-empty answers, no horizontal overflow at a 1280 px desktop viewport. The two full-page screenshots were observed. It is not a test of the notebook/markdown interface or of VS Code, nor of mobile layout, native popups or individual access to overlapping samples.
Screenshots/report: ops/visual/browser; gate: 21 steps. This section prevails over the following historical counts.

## Current tranche — STL and tour

The manifest now covers six notebooks: Core/03 and TimeSeries/06–10, 38 SVGs in total. Additional commands, after a Release build of MathemaSharp and PlotSharp:

```sh
dotnet run --file ops/RunMigratedCoreNotebook.cs -- --id stl
dotnet run --file ops/RunMigratedCoreNotebook.cs -- --id tour
```

STL: 6 SVGs and required tables; tour: 5 SVGs without an obligation of tables. `requireTable` in the manifest is verified by the runner and by the tests, `requireGap` keeps the smoothing check. The gate automatically generates the migrated steps from the manifest, without duplicating the list of ids. The browser and the rasteriser follow the same manifest; 38 charts verified in Edge, the 11 new screenshots observed. Gate: 19 steps. Browser prerequisite: Microsoft Edge installed.
This section prevails over the following historical counts. Limits unchanged: overlapping targets, OS popups, VS Code and distribution not certified.

## Browser and visual review — current verification

`dotnet run --file ops/VerifyBrowserCharts.cs` requires Microsoft Edge installed; it uses Playwright with headless Edge Chromium and inline SVG documents without network requests. Verifies 27 charts: texts in the SVG viewport, no title/text bounding-box collision, at least one reachable hit target with a title per chart. Produces screenshots and report in ops/visual/browser. Included in the gate (now 17 steps).
The browser had detected three title/legend collisions: fixed through the opt-in SeparateLegendRow in the PlotSharp sources, enabled by IndexedCharts. Tooltips added to the stems. The 19 rasters of the new notebooks 06/08 were observed; three Edge screenshots after the fix observed separately. The rasterisation now follows the whole manifest and produces 27 PNGs.
Explicit limits remain: overlapping targets do not guarantee individual access to every sample; the operating system's native popup and the VS Code renderer not verified. The report counts total/reachable targets, without declaring complete coverage. Test on the browser outputs distinct from the real execution.

## Migrated notebooks — shared manifest

`ops/migrated-notebooks.json` records id, path, expected SVG count and gap requirement. From MathemaSharp, after a Release build of MathemaSharp and PlotSharp:

```sh
dotnet run --file ops/RunMigratedCoreNotebook.cs -- --id core
dotnet run --file ops/RunMigratedCoreNotebook.cs -- --id smoothing
dotnet run --file ops/RunMigratedCoreNotebook.cs -- --id autoregression
dotnet run --file ops/RunMigratedCoreNotebook.cs -- --id arima
```

Counts: 2, 6, 6, 13 SVGs (27 in total). Tables preserved; all the runners in the gate. The command without arguments remains Core and `--smoothing` remains compatible. Manifest/tests on the outputs do not replace the real execution. The preliminary review includes the eight Core/07 charts and the 19 new 06/08 rasters; the Edge report verifies 27 SVGs and three screenshots of the corrected cases were observed. It is not equivalent to a test of the VS Code renderer.

## Register of suspended tests

The gate produces a new TRX and the report `ops/validation/pysharp-skips.md`, also kept next to the TRX in the gate's timestamped directory. In the current run: 12 PostgreSQL tests without a reachable server and one opt-in pretrained theory. The suspended tests are not passed and are not waivers. Credentials must stay in the environment, never in the sources.
The TRX parser is tested with six xUnit cases: namespace, counts, failures, missing reasons and empty/incomplete evidence. The two new operational projects Ecosystem.Validation target .NET 10; they do not change the .NET 11 targets of the existing numerical libraries.

## Smoothing/Kalman and graphical review

`TimeSeries/07-ts-smoothing-kalman.ipynb` also uses the PlotSharp bootstrap. Runner: `dotnet run --file ops/RunMigratedCoreNotebook.cs -- --smoothing`. Verifies six SVGs and at least one broken line on the gap; tables preserved through `shared/Presentation.csx`, common also to the legacy renderer.
In local builds, NaN Y breaks Lines/Panels; Infinity, non-finite X, entirely missing series and stems/bar with NaN are rejected. The previous preview packages remain finite-only. No implicit pack/distribution.
`dotnet run --file ops/RasterizeNotebookEvidence.cs` produces 27 review PNGs and a hash manifest in ops/visual, from real outputs. The gate regenerates the artifacts but does not run an automatic visual review. Eight images were observed: gap, curves, titles and legends readable. The clipping of the sample markers was fixed in local builds through an overlay for centres within the domain; two regenerated and observed spectra show complete circles. Highlight and browser keep separate checks. The label of the spectra is now k, not Lag. The Svg.Skia raster is a review tool, not a PlotSharp PNG backend nor a browser proof.

## Migrated application notebook

`notebooks/Core/03-complex-signals.ipynb` now uses `shared/MathemaSharp.PlotSharp.csx`, without the legacy renderer. Run the Release build of both libraries, then `dotnet run --file ops/RunMigratedCoreNotebook.cs`. The runner sets the .NET 11 roll-forward for JupyterNet and verifies two SVGs after clearing the previous outputs. The baseline also builds PlotSharp before the execution. This path is JupyterNet, distinct from the JupyterSharp pilots.

## Opt-in graphics migration

After `ops/RunEcosystemPilot.cs`, run `dotnet run --file ops/RunIndexedChartsPilot.cs`.
The notebook `03-indexed-charts.ipynb` loads `shared/PlotSharpCharts.csx`: Chart.Lines/Panels/Stems API delegated to PlotSharp.IndexedCharts, four XML-verified SVGs and previous outputs cleared before the execution. The runner is included in the gate.
Do not load the facade and Charts.csx together: they expose the same names. Finite double data are supported; layout/tick/tooltip differ and non-finite gaps remain with the legacy renderer. It is not a complete migration nor a visual approval.

## Ecosystem — updated verification

```sh
dotnet run --file ops/ValidateEcosystem.cs
```

Runs build/test of the six solutions, NuGet audit, baseline of 24 notebooks, PySharp kernel build, twin/precision notebooks, MatSharp notebooks, three JupyterSharp NuGet pilots and four application notebooks migrated to PlotSharp. Includes TRX reports and review raster: 16 steps; rasterisation is not equivalent to a visual review. The Edge verification of the 27 SVGs adds the seventeenth step, after the raster. Logs and reports: `D:\Dev\BuildArtifacts\ecosystem-validation`. It does not run benchmarks nor pack and does not ignore failures. Suspended tests remain visible in the suites.

For the separate pilots:

```sh
dotnet run --file ops/RunEcosystemPilot.cs
dotnet run --file ops/RunLanguageInteropPilot.cs
```

The first restores the packages in an isolated cache and installs the JupyterSharp CLI locally; the second uses that CLI and those packages. Real outputs saved in `notebooks/Ecosystem/01-signal-spectrum.ipynb` and `02-typed-language-interop.ipynb`. The first shows mathematics and SVG; the second runs Python/MATLAB through C# embedding, not native language plugins.

### Typed MatSharp: use of A \\ b

```matlab
A = [decimal128(1) decimal128(0); decimal128(0) decimal128(1)];
b = [decimal128('1.0000000000000000000000001'); decimal128(2)];
x = A \\ b;
x(1) - decimal128(1)  % 1e-25
```

In the host first register `MatSharpLib.NDSharpBridge.NDSharpFunctions.Register(engine)`. LU for square, QR for overdetermined; RHS with compatible rows and one or more columns. Inputs copied, result column-major in the same type. Underdetermined, singular systems or types without an adapter are rejected; no new right matrix division. Thresholds/rank are those of the shared kernels, not a universal MATLAB certification.

### PySharp: selection of generic CLR types

The host can inject `typeof(List<>)` as `ClrList` and `typeof(Decimal128)` as `D128` through `PyEngine.SetVariable`. In the language:

```python
from mathema import decimal128
List128 = ClrList[D128]
values = List128()
values.Add(decimal128('1.0000000000000000000000001'))
assert values[0] - 1 == decimal128('1e-25')
```

The selection requires an open CLR definition and CLR arguments of the correct arity; the constraints are applied. It does not infer the type, does not turn Python lists into typed NumPy and does not automatically resolve all the generic families from the imports. The mathema module accepts strings/integers and Decimal values of the same format; it does not recover precision from float literals already rounded.


## FFT benchmark — first .NET 11 measurement

```sh
dotnet run --file ops/RunFftBenchmarks.cs
```

BenchmarkDotNet 0.15.8 does not recognise .NET 11 RC in the out-of-process toolchain: the runner uses in-process ShortRun, 3 warm-ups and 3 iterations, one launch. Preliminary measurement, not a definitive comparison between algorithms or formats. Results and logs: `D:\Dev\BuildArtifacts\MathemaSharp\benchmarks`.

Host: Windows 11, Intel i7-11370H, .NET 11 RC3 x64. Complex double data.

| Operation | N | Mean | Allocations/op |
|---|---:|---:|---:|
| FFT | 64 | 1.462 µs | 1.02 KB |
| IFFT | 64 | 1.609 µs | 1.02 KB |
| FFT Bluestein | 1009 | 206.236 µs | 191.70 KB |
| IFFT Bluestein | 1009 | 216.258 µs | 207.49 KB |
| FFT radix-2 | 1024 | 27.478 µs | 16.02 KB |
| IFFT radix-2 | 1024 | 30.097 µs | 16.02 KB |

The BenchmarkDotNet report contains confidence intervals and deviations. Different lengths: the ratio of the times is not a like-for-like comparison. Do not replace a transform of length 1009 with padding to 1024 without evaluating the different semantics. Out-of-process measurements, other types and comparison with the DFT remain.

## Full baseline — one command

From Windows, in the root:

```sh
dotnet msbuild ops/validate.proj -t:Baseline
```

Compiles Release, restores JupyterNet, runs the **22 notebooks explicitly selected** in ops/baseline-notebooks.json updating the outputs in place, then runs the Release tests. Saves SDK, installed runtimes, test counts, notebook outcomes, exclusions and logs in `ops/artifacts/baseline/<timestamp-id>/report.json` and `summary.md`. Non-zero exit code on errors; the report is also produced in case of a handled failure.

NDSharp, PySharp and scenarios are not in the selection: 7 notebooks excluded with reasons in the report. The 3 C#/PySharp tests remain suspended; the solution's build/test continues to include the existing NDSharp tests, without modifying their code. It does not run benchmarks, Python, publish or migration of the consumers. The notebook runtime uses LatestMajor roll-forward with prerelease; reproducibility requires compatible SDK/runtime and feeds, not a completely pinned environment image.

Only build and tests, **without declaring the notebooks executed**:

```sh
dotnet msbuild ops/validate.proj -t:BuildAndTest
```

This mode records FullBaseline=false and notebooks NotExecuted; the output tests read those already saved. Last complete baseline verified: build without warnings/errors, 22 notebooks run, 272 tests passed and 3 suspended.

## Consolidation notebooks — run

| Library | Verified Usage | Public API catalogue |
|---|---|---|
| Core | [11-consolidation](notebooks/Core/11-consolidation.ipynb) | [12-api-reference](notebooks/Core/12-api-reference.ipynb) |
| LinearAlgebra | [11-consolidation](notebooks/LinearAlgebra/11-consolidation.ipynb) | [12-api-reference](notebooks/LinearAlgebra/12-api-reference.ipynb) |
| TimeSeries | [11-consolidation](notebooks/TimeSeries/11-consolidation.ipynb) | [12-api-reference](notebooks/TimeSeries/12-api-reference.ipynb) |
| Quantum | [11-consolidation](notebooks/Quantum/11-consolidation.ipynb) | [12-api-reference](notebooks/Quantum/12-api-reference.ipynb) |

The four API catalogues are also run: reflection of the Release assemblies on the .NET 11 runtime, with exported types, declared public members and constraints. Regeneration: `dotnet msbuild ops/reference-notebooks.proj -t:Run`. The catalogues do not certify behaviour or coverage and do not reproduce all the source annotations (nullable, tuples, ref/readonly).

The four notebooks were run with JupyterNet on the .NET 11 runtime, saving the outputs of the six formats: Half, float, double, Decimal32/64/128. The References are focused on the consolidated kernels, not on the whole surface of the libraries. Fixtures and comparisons are in T; the simple cases do not certify universal accuracy.

To rerun them from the root (requires the JupyterNet tool restorable from the configured feeds):

```sh
dotnet msbuild ops/consolidation-notebooks.proj -t:Run
```

The command compiles Release, sets the .NET 11 roll-forward and updates the outputs in place. Bootstrap `notebooks/shared/MathemaSharp.Numerics.csx`, without Charts/NDSharp dependencies. The xUnit tests verify structure and presence of the outputs; they do not run the kernel. This verification does not extend the execution state to the other notebooks nor restore the three suspended C#/PySharp comparisons.

### Previous Core examples — rerun

The Core notebooks 01–05 were rerun on the .NET 11 RC3 runtime. 05 includes Decimal32/64/128, Complex<T>, NaN/infinity and partial parsing; 04 checks environment and SIMD correctness, it does not produce statistical performance measurements. Notebooks 01–03 include contracts and links to the Reference.

```sh
dotnet msbuild ops/core-notebooks.proj -t:Run
```

The runner supports `-Module Core|LinearAlgebra|TimeSeries|Quantum` to limit the selection. With Module Core it does not run other modules or PySharp; with TimeSeries the recursive selection may include the PySharp notebooks. The other notebooks are not declared rerun by this tranche.

### LinearAlgebra and Quantum — introductory examples rerun

- [LU and least squares](notebooks/LinearAlgebra/01-lu.ipynb): pivoting, residual, inverse, reuse, Decimal128 QR and norms.
- [Quantum operators](notebooks/Quantum/01-operators.ipynb): normalisation on extreme amplitudes, eigenstates, diagonalisation, density and Decimal128 evolution.

Both contain contracts and executable checks, with .NET 11 outputs saved. The Quantum case verifies error ≤1e-28 for H=X, t=π/2, not for every matrix.

```sh
dotnet msbuild ops/algebra-quantum-notebooks.proj -t:Run
```

### C# TimeSeries — examples rerun

Notebook 06 (baseline/AR), 07 (smoothing/Kalman), 08 (ARIMA/VAR/GARCH) and tour 10: .NET 11 outputs saved, contracts and Reference links updated.

```sh
dotnet msbuild ops/timeseries-notebooks.proj -t:Run
```

The runner uses `-Module TimeSeries -TopLevelOnly` and selects only 06–08 and 10. It does not run scenarios, PySharp or 09 (NDSharp bridge). `-Filter` uses PowerShell wildcards, also ranges such as `0[6-8]*`. The C# execution does not demonstrate agreement with the PySharp twin; the related tests remain suspended.

### Independent numerical oracles

[Validation notebook](notebooks/TimeSeries/13-independent-oracles.ipynb): gamma Q and the Hilbert12 counterexample, with real outputs saved.

```sh
# Consumes the saved fixtures: does not require Python
dotnet msbuild ops/oracle-notebook.proj -t:Run
dotnet test src/tests/MathemaSharp.TimeSeries.Tests --filter FullyQualifiedName~IndependentOracleTests

# Regenerate the fixtures on Windows: requires Python 3 and access to the pip feed
dotnet msbuild ops/numerical-oracles.proj -t:Setup,Generate
```

[Quantum oracles](notebooks/Quantum/13-independent-oracles.ipynb): non-normal/complex MatrixExp and very unbalanced eigenvalues, with real outputs. Run: `dotnet msbuild ops/quantum-oracle-notebook.proj -t:Run`. Test: `dotnet test src/tests/MathemaSharp.Quantum.Tests --filter FullyQualifiedName~IndependentQuantumOracleTests`.

The generator uses mpmath 1.3.0 with 200 digits, isolated in ops/.venv-oracles (ignored by Git). The fixtures contain 160-digit strings. The C# tests do not invoke Python or MathemaSharp to compute the references. Tolerances and limits are in ARCHITECTURE and ROADMAP; a small residual does not certify accuracy on ill-conditioned matrices.

### Solution with diagnostics

```csharp
using MathemaSharp.Arrays;
using MathemaSharp.LinearAlgebra;

var report = LinearSystemDiagnostics.Solve(
    NDArray<double>.From(new double[,] { { 2, 0 }, { 0, 4 } }), [2, 8]);
// Solution=[1,2], ConditionInfinityEstimate=2, IsIllConditioned=false
```

[Executed notebook](notebooks/LinearAlgebra/13-solve-diagnostics.ipynb). Launch: `dotnet msbuild ops/diagnostics-notebook.proj -t:Run`.

`NormwiseBackwardErrorInfinity` (alias `NormwiseBackwardError`) and `RelativeResidualInfinity` are computed in T with scaling/FMA. `ConditionInfinityEstimate` requires n additional solves: use it when needed, it does not replace the fast Solve. The `IsIllConditioned` flag is a warning based on rcond ≤ sqrt(epsilon), not a guarantee on the accuracy of the solution.

## Console

From the root:

```sh
dotnet run --project src/apps/MathemaSharp.Lab -- --topic generic
dotnet run --project src/apps/MathemaSharp.Lab -- --topic precision
dotnet run --project src/apps/MathemaSharp.Lab -- --topic decimal
dotnet run --project src/apps/MathemaSharp.Lab -- --topic complex
dotnet run --project src/apps/MathemaSharp.Lab -- --topic integers
dotnet run --project src/apps/MathemaSharp.Lab -- --topic simd
dotnet run --project src/apps/MathemaSharp.Lab -- --topic quantum
dotnet run --project src/apps/MathemaSharp.Lab -- --topic timeseries
```

The `quantum` topic shows inner product, Pauli expectation values, commutator, eigenvalues, time evolution and density matrix; see [QUANTUM.md](QUANTUM.md). The `timeseries` topic goes through benchmark, Yule-Walker, Hannan-Rissanen, Kalman/SES, GARCH and STL on simulated data with known parameters; see [TIMESERIES.md](TIMESERIES.md).

Without options `all` is selected. Unknown topic: exit code 2 and error log. Configuration through Microsoft.Extensions.Hosting: also the environment variable `topic`; the command line prevails. Numeric output with invariant culture.

Significant results: `0.1+0.2` double = `0.30000000000000004`; decimal = `0.3`. `[1e16,1,1,-1e16]`: naive sum 0, Kahan 2. Three rows of 0.005: ToEven per row 0.00, on the total 0.02. For z=3+4i: Hermitian dot 25, bilinear -7+24i.

## Benchmarks

```sh
dotnet run -c Release --project src/benchmarks/MathemaSharp.Benchmarks -- --list flat
dotnet run -c Release --project src/benchmarks/MathemaSharp.Benchmarks -- --filter '*DotBenchmarks*' --job Dry --artifacts ops/artifacts/benchmarks
dotnet run -c Release --project src/benchmarks/MathemaSharp.Benchmarks -- --filter '*SumBenchmarks*' --job Short --artifacts ops/artifacts/benchmarks
dotnet run -c Release --project src/benchmarks/MathemaSharp.Benchmarks -- --filter '*IntegerBenchmarks*' --artifacts ops/artifacts/integers
dotnet run -c Release --project src/benchmarks/MathemaSharp.Benchmarks -- --filter '*ComplexBenchmarks*' --artifacts ops/artifacts/complex
```

`Dry`: verification only; `Short`: exploration; default job: more robust measurements. Do not compare with a debugger or from Stopwatch in a notebook. Close concurrent loads and record the effective runtime, CPU, GC and JIT. CSV/HTML/Markdown produced automatically. Comparable rows have the same N; different types have different precision contracts. Arrays prepared outside the measurement; the DFT instead deliberately allocates the output. SIMD and LINQ can change the order of the sum.

The local Dry run executed all four Dot combinations (N=31,4099). The cold-start means in the order of milliseconds include non-representative warm-up/JIT: they do not mean that SIMD is slower. No measurements are available on the new .NET 11 IEEE decimals.

## Notebooks (JupyterNet)

> **Note (2026-10-30):** JupyterNet has been removed from the suite; notebooks run in JupyterSharp (`jupytersharp`), see the Installation section. The description below is kept as the record of how the notebooks were originally wired.

JupyterNet kernel (C#, Roslyn scripting, repository `D:\Dev\2026\repos\JupyterNet`), tool `jupyternet` from the local feed `D:\Dev\NuGetLocalFeed` (manifest in `.config/dotnet-tools.json`, `dotnet tool restore`). The notebooks are saved **executed**, with output and SVG charts.

```powershell
./scripts/run-notebooks.ps1                    # Release build + runs all the notebooks (C# and PySharp, also those of the scenarios)
./scripts/run-notebooks.ps1 -Filter '0[6-9]*'  # time series only
```

Interactive: VS Code with the JupyterNet extension, notebook type `jupyternet-notebook`.

How they are linked to the libraries (requires JupyterNet ≥ 0.3.0, version pinned in the tool manifest):
- every notebook starts with `#load "shared/MathemaSharp.csx"`, relative to the notebook's folder; that file references `artifacts/bin/*/release/*.dll` with `#r` relative to itself. No absolute path: the repository can be moved;
- the `using` directives of a `#load` do not propagate: each notebook declares its own;
- `Console.WriteLine` ends up in the notebook (the C# kernel captures it since 0.3.0), grouped by cell and in order with respect to the charts;
- `shared/Kernel.csx` sets the invariant culture also as the default of the threads, because each cell can run on a different thread;
- `shared/Charts.csx`: static SVG charts (`Chart.Lines`, `Chart.Panels`, `Chart.Stems`) and `Table.Show`, via `Display.Html`;
- notebook 05 runs on the .NET 11 RC2 runtime via `DOTNET_ROLL_FORWARD=LatestMajor` + `DOTNET_ROLL_FORWARD_TO_PRERELEASE=1`: Roslyn compiles against the assemblies of the running runtime, so Decimal32/64/128 and Complex<T> are available.

## Packages

```powershell
./scripts/pack.ps1            # artifacts/package/release/*.nupkg
./scripts/pack.ps1 -Publish   # also copies into the local feed (increase <Version> first)
```

## Libraries: Usage

The didactic samples are in `notebooks/<lib>/`; the shared helpers are in `notebooks/shared/`. The outputs were cleared during the migration: rerun the notebooks before considering them verified. The Lab console remains a verification harness, not the catalogue of the samples.

### MathemaSharp.Core — Usage

Namespace: `MathemaSharp.Core`. Notebooks: `notebooks/Core/`.

- [01-generic-math](notebooks/Core/01-generic-math.ipynb)
- [02-precision-decimal](notebooks/Core/02-precision-decimal.ipynb)
- [03-complex-signals](notebooks/Core/03-complex-signals.ipynb)
- [04-performance](notebooks/Core/04-performance.ipynb)
- [05-dotnet11-decimals](notebooks/Core/05-dotnet11-decimals.ipynb)

### MathemaSharp.LinearAlgebra — Usage

Namespace: `MathemaSharp.LinearAlgebra`. Notebooks: `notebooks/LinearAlgebra/`.

- [01-lu](notebooks/LinearAlgebra/01-lu.ipynb)

Matrices are `NDArray<T>` of `MathemaSharp.Arrays` (`NDArray<T>.From(new T[,] { ... })` copies a CLR array into one). Use `LuFactorization<T>.Create(matrix)` and `Solve(rhs)` to reuse the same factorisation; nearly singular pivots are rejected.

### MathemaSharp.Quantum — Usage

Namespace: `MathemaSharp.Quantum`. Notebooks: `notebooks/Quantum/`.


### MathemaSharp.TimeSeries — Usage

Namespace: `MathemaSharp.TimeSeries`. Notebooks: `notebooks/TimeSeries/`.

- [06-ts-reference-autoregression](notebooks/TimeSeries/06-ts-reference-autoregression.ipynb)
- [07-ts-smoothing-kalman](notebooks/TimeSeries/07-ts-smoothing-kalman.ipynb)
- [08-ts-arima-var-garch](notebooks/TimeSeries/08-ts-arima-var-garch.ipynb)
- [09-ts-stl-ndsharp](notebooks/TimeSeries/09-ts-stl-ndsharp.ipynb)
- [10-ts-libreria-tour](notebooks/TimeSeries/10-ts-libreria-tour.ipynb)
- [10-ts-libreria-tour](notebooks/TimeSeries/pysharp/10-ts-libreria-tour.ipynb)
- [A1-magazzino-frigorifero-csharp](notebooks/TimeSeries/Scenarios/A-magazzino-frigorifero/A1-magazzino-frigorifero-csharp.ipynb)
- [A1-magazzino-frigorifero-pysharp](notebooks/TimeSeries/Scenarios/A-magazzino-frigorifero/A1-magazzino-frigorifero-pysharp.ipynb)
- [D1-fotovoltaico-csharp](notebooks/TimeSeries/Scenarios/D-fotovoltaico/D1-fotovoltaico-csharp.ipynb)
- [D1-fotovoltaico-pysharp](notebooks/TimeSeries/Scenarios/D-fotovoltaico/D1-fotovoltaico-pysharp.ipynb)

### NDSharp.Mathema — Usage

Namespace: `NDSharp.Mathema`. Notebooks: `notebooks/NDSharp/`.


The bridge uses runtime dtype/storage and still contains conversions via double: it is not an entirely Generic Math kernel. The STL notebook in TimeSeries shows the integration.

### Geometry source preview
Installation: use a ProjectReference to `src/libs/MathemaSharp.Geometry/MathemaSharp.Geometry.csproj` (no package published).
```csharp
using MathemaSharp.Geometry;
var v = new Vector2<double>(3, 4);
var unit = v.Normalize(); // length 1
```
Angles are unsigned radians; zero/nonfinite normalization throws ArgumentException. Projection and angles reject zero reference vectors.

### Matrix3 source preview
Installation: ProjectReference to MathemaSharp.Geometry.csproj, no published package.
```csharp
var m = Matrix3<double>.Translation(4, 5) * Matrix3<double>.Scale(2, 3);
var p = m.TransformPoint(new Vector2<double>(2, 3)); // (8, 14)
var original = m.Inverse().TransformPoint(p);
```
Matrices act on column vectors; transform composition applies the right-hand matrix first.

### Matrix4 source preview
Installation: ProjectReference to MathemaSharp.Geometry.csproj; no published package.
```csharp
var m = Matrix4<double>.Translation(4,5,6) * Matrix4<double>.RotationZ(Math.PI/2);
var p = m.TransformPoint(new Vector3<double>(1,0,0));
var direction = m.TransformDirection(new Vector3<double>(1,0,0));
```
Right-handed rotations, angles in radians, right-hand composition first. Directions require affine matrices.

### Quaternion source preview
Installation: ProjectReference to MathemaSharp.Geometry.csproj, no published package.
```csharp
var q = Quaternion<double>.FromAxisAngle(new Vector3<double>(0,0,1), Math.PI/2);
var rotated = q.Rotate(new Vector3<double>(1,0,0));
var halfway = Quaternion<double>.Slerp(Quaternion<double>.Identity, q, 0.5);
var roundTrip = Quaternion<double>.FromRotationMatrix(q.ToRotationMatrix());
```
Angles are radians. Normalize and rotation reject zero/nonfinite quaternions. SLERP normalizes endpoints and chooses the shortest path; t must be finite and in [0,1].

### Polygons source preview
Installation: ProjectReference to MathemaSharp.Geometry.csproj; no published package.
```csharp
Vector2<double>[] square = [new(0,0),new(2,0),new(2,2),new(0,2)];
var area = Polygons.SignedArea<double>(square); // 4
var center = Polygons.Centroid<double>(square); // (1,1)
var location = Polygons.LocatePoint<double>(square, new(1,1)); // Inside
var hull = Polygons.ConvexHull<double>(square);
```
Polygons close implicitly. Simplify treats input as an open polyline and accepts finite nonnegative tolerance. Boundary is distinct from Inside.

### Intersections source preview
Installation: ProjectReference to MathemaSharp.Geometry.csproj, no published package.
```csharp
var hit = Intersections.SegmentSegment(
    new Segment2<double>(new(0,0), new(2,2)),
    new Segment2<double>(new(0,2), new(2,0))); // Point at (1,1)
var inside = Intersections.InsideCircle(new Vector2<double>(3,4), new(0,0), 5);
```
Inspect Kind before using result coordinates. PointPolygonDistance is to the filled polygon (zero inside), not distance to its boundary. Ellipses are axis-aligned.

### Iso-contours source preview
Installation: ProjectReference to MathemaSharp.Geometry.csproj, not a published package.
```csharp
var segments = IsoContours.MarchingSquares(NDArray<double>.From(new double[,] {{0,2},{0,2}}), 1d);   // using MathemaSharp.Arrays
```
Coordinates are sample indices; optional mask excludes cells touching a masked vertex. For PlotSharp users all existing overloads remain unchanged.

### Legacy perspective camera
Installation: ProjectReference to MathemaSharp.Geometry.csproj, no published package.
```csharp
var p = Camera<double>.Project((-1d,1d),(-1d,1d),(-1d,1d),
    30,-60,200,160,100,80,0,0,0);
```
Angles are degrees; viewport width/height/mids are caller supplied. Screen Y increases downward. No orthographic/clipping mode. Singular input retains legacy IEEE results.

## Machine learning: trees and gradient boosting

Both packages are on the feed `https://nuget.marcoparenzan.com/v3/index.json`:

```powershell
dotnet add package MathemaSharp.Learning --prerelease
dotnet add package MathemaSharp.Neural --prerelease
```

Saving and loading models starts with `0.2.0-net11-preview.2`.

```csharp
using MathemaSharp.Arrays;
using MathemaSharp.Learning;

var x = NDArray<double>.From(new double[,] { { 1, 20 }, { 2, 18 }, { 3, double.NaN }, { 4, 25 } });   // one row per observation; NaN = missing
double[] y = [1.0, 1.2, 3.1, 3.3];

var tree = RegressionTree.Fit<double>(x, y, new() { MaxDepth = 2 });
var model = GradientBoosting.Fit<double>(x, y, new() { Rounds = 50, LearningRate = 0.1 });
double one = model.Predict([2.5, 19]);
double[] importance = model.GainImportance();
```

- **Probability** of a 0/1 target: `Loss = BoostingLoss.Logistic`. **Quantile**: `Loss = BoostingLoss.Quantile, QuantileLevel = 0.9`.
- **Choose the number of trees**: pass a validation set and `EarlyStoppingRounds`; for time series it must come after the training rows.
- **Against overfitting**: `Tree = new() { MaxDepth, MinSamplesLeaf, L2, MinSplitGain }`, `RowFraction`, `FeatureFraction` (with `Seed`). Boosting uses `L2 = 1` by default, but a `Tree` of your own starts from `L2 = 0`: set it explicitly.
- Trees do not extrapolate: remove a trend before fitting.

Example: `notebooks/Learning/01-gradient-boosting.ipynb`.

### Collaborative filtering

```csharp
using MathemaSharp.Learning;

List<Rating<double>> ratings = [new(0, 0, 5), new(0, 1, 4), new(1, 0, 4), new(1, 2, 1), new(2, 1, 5), new(2, 2, 2)];   // user, item, score
var films = MatrixFactorization.FitAls(ratings, users: 3, items: 3, new() { Factors = 2, L2 = 0.5 });
double estimate = films.Predict(0, 2);
var suggestions = films.Recommend(user: 0, count: 2);       // only items the user has not rated
var similar = films.SimilarItems(item: 0, count: 2);
```

Choose `Factors` and `L2` on cells kept apart, and compare with `Factors = 0` (mean and biases only). `FitSgd` takes the same options plus `LearningRate` and `Decay`. Example: `notebooks/Learning/02-collaborative-filtering.ipynb`.

## Saving and loading models

```csharp
using MathemaSharp.Learning;
using MathemaSharp.Neural;

model.Save("boosting.json");                                            // a fitted BoostedTrees<double>
var again = BoostedTrees<double>.Load("boosting.json");

gpt.Save("gpt.json");                                                   // a TinyGpt<float>, with its options
var sameGpt = TinyGpt<float>.Load("gpt.json");

net.SaveParameters("net.json");                                         // a network assembled by hand: parameters only
var sameShape = new Perceptron<float>(new Random(0), 2, 8, 2);
sameShape.LoadParameters("net.json");
```

`Save` and `Load` take a path or a `Stream`, on `RegressionTree<T>`, `BoostedTrees<T>`, `FactorModel<T>`, `ActionValues<T>`,
`BpeTokenizer`, `ExactIndex<T>`, `HnswIndex<T>`, `TinyGpt<T>`, `Diffusion<T>` and `PolicyGradient<T>`.

- The values come back bit for bit, in every number format, whatever the culture of the machine.
- Load with the number type used to save: there is no conversion. A file of another kind or a damaged one gives `InvalidDataException`.
- Optimiser state and random draws of the networks are not saved: the loaded model predicts the same, but resumed training
  does not repeat an uninterrupted one. An `HnswIndex` instead keeps growing exactly as before.
- The tokenizer is saved apart from the model that uses it.

## Neural networks, language models, search and reinforcement learning

Each block has an executed notebook in `notebooks/Learning`.

```csharp
using MathemaSharp.Neural;

var x = Variable<float>.From([0, 0, 0, 1, 1, 0, 1, 1], 4, 2);        // exclusive or
var net = new Perceptron<float>(new Random(3), 2, 8, 2);
var adam = new Adam<float>(net.Parameters) { Rate = 0.05f };
for (int step = 0; step < 200; step++)
{
    adam.ZeroGrad();
    net.Forward(x).CrossEntropy([0, 1, 1, 0]).Backward();
    adam.Step();
}
```

A `Variable<T>` holds an `NDArray<T>` (`Value`) and its gradient (`Grad`), both from `MathemaSharp.Arrays`; operands broadcast as in NumPy.
Data and hyperparameters are of the element type `T`: rates and discounts are properties (`Rate`, `Momentum`, `LearningRate`, `Discount`).

- **Images:** `Convolution2d`, `MaxPool2d` on [batch, channels, height, width] (notebook 04).
- **Text:** `BpeTokenizer.Train(corpus, size)`, then `new TinyGpt<float>(new(tokenizer.Vocabulary.Count))` (notebook 05).
- **Generation:** `new Diffusion<float>(new(Dimension: 2))`, `Loss(data, batch)` with `data` an `NDArray<float>` [count, 2], `Sample(count)` returning the same shape (notebook 07).

```csharp
using MathemaSharp.Learning;

var world = new GridWorld<double>(["...G", ".#.X", "S..."], new() { Slip = 0.2 });
var (values, returns) = ReinforcementLearning.QLearning(world);

var index = new HnswIndex<float>(dimension: 3, VectorDistance.Cosine);
index.Add([1, 0, 0]); index.Add([0, 1, 0]);
var nearest = index.Search([0.9f, 0.1f, 0], 1);
```

## Circuits

Package `MathemaSharp.Circuits` (0.1.0-net11-preview.3 in the local feed). A netlist has one part per line: name, two nodes, the control if any,
value. The first letter is the kind (`R C L V I E G F H D Q M J`), node `0` is the ground.

```csharp
using MathemaSharp.Circuits;
var circuit = Netlist.Parse(["V1 in 0 step(0,5,0)", "R1 in out 1k", "C1 out 0 1u"]);
var run = CircuitAnalysis.Transient(circuit, step: 1e-5, end: 5e-3);     // also CircuitAnalysis.Dc and CircuitAnalysis.Ac
Console.WriteLine(run.NodeVoltages["out"][^1]);
```

Sources take a number, `ac(amplitude,degrees)`, `sin(offset,amplitude,hertz)`, `step(before,after,time)` or
`pulse(low,high,delay,width,period)`; write them without spaces. 
Nonlinear parts (solved with Newton's method, in DC, transient and AC):

| Line | Nodes | Parameters |
|---|---|---|
| `D1 a k` | anode, cathode | `is= n= bv= ibv= t=` |
| `Q1 c b e npn` (or `pnp`) | collector, base, emitter | `is= bf= br= va= t=` |
| `M1 d g s nmos` (or `pmos`) | drain, gate, source | `k= vt= lambda=` |
| `J1 d g s njf` (or `pjf`) | drain, gate, source | `idss= vp= lambda=` |

The current reported for them is the one entering the first node. An AC analysis of a circuit with nonlinear parts is a small-signal one: it is
linearised at the DC operating point, and only `ac()` and `sin()` sources drive it. There are no junction capacitances, and the gate junction of
a JFET does not conduct.
