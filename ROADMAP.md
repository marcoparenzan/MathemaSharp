# MàthemaSharp — roadmap

## Arrays: one typed array under the dynamic one (2026-12-12, branch, not merged)

Phases 0 to 4 of [ARRAYS-PLAN.md](ARRAYS-PLAN.md) done. Next:
5 NDSharp delegates, 6 consumers, 7 close.

## Current common-core step 2: lane kernels for reductions and scans (2026-11-02)

New library `MathemaSharp.Kernels` 0.1.0-net11-preview.2 (BCL only, no dependency on Core or NDSharp; not packed, not in the feed).
`Lane(Length, Inner, Outer)` describes how a contiguous buffer is visited: a MATLAB column-major dimension and a NumPy row-major axis
give the same triple, so one kernel serves both. Semantic choices are parameters: `NanPolicy` (Propagate, Omit), `SumMethod` (Sequential,
Compensated, Pairwise = `numpy.add.reduce`), `VarianceMethod` (Welford, TwoPass = NumPy), `ddof`, `ScanOp`, `ScanDirection`, the index base is left to the adapters.

| Static class | Methods |
|---|---|
| `Reductions` | `Sum`, `SumOfSquares`, `Product`, `Mean`, `Variance`, `StandardDeviation`, `Range`, `Min`, `Max` (with 0-based indices), `Median`, `Any`, `All`, `CountNonZero` |
| `Scans` | `Scan` (sum, product, max, min; forward or reverse), `Difference` (order n) |
| `Statistics` (2026-11-06) | `Quantile` (13 methods: Hyndman-Fan 1 to 9 plus NumPy's lower, higher, nearest, midpoint; positions in double, weights converted to the data type; MATLAB/Octave = `Hazen`, NumPy = `Linear`), `Mode` (smallest of the ties), `Histogram` (`ClosedInterval` = NumPy, `ExactLastEdge` = MATLAB `histc`; counts by binary search on the edges), `Trapezoid` (uniform or with positions), `Gradient` (uniform or non-uniform, edge order 1) |

Tests: `tests/MathemaSharp.Kernels.Tests`, 38 cases (six floating-point formats against an independent gather, NaN/infinity/signed-zero rules, the
pairwise algorithm checked against its textbook form for 8–128 elements and above, two-pass variance, strided lanes, empty lanes, contract violations,
allocation-free warm calls). Consumers: the MatSharp bridge (`MatSharpLib.NDSharp`, MATLAB defaults) and `PySharpLib.Numpy` (NumPy defaults).
Benchmarks: `benchmarks/MathemaSharp.Benchmarks/ReductionBenchmarks.cs` (see ARCHITECTURE).

2026-11-06, later: `Max`, `Min` and `Scan` accept any `INumber` (integers); `SumMethod.SequentialFromFirst` (numpy along a strided axis); `Variance`/`StandardDeviation` take separate sum methods for the mean and the squared deviations. NDSharp now runs its nine reductions and scans, `median`, `percentile` and `quantile` on them. `Median` has `MedianAverage` (OverflowSafe for MATLAB, Mean for NumPy). Kernel tests: 143. New `Fourier` class (2026-11-06, moved from NDSharp without changes of the algorithm): `Transform` (radix-2 for powers of two, Bluestein otherwise, exact twiddle factors), `MakeHermitian`, `InverseReal`, `Scale` for `FourierNorm`, `Frequencies`, `RealFrequencies`. Open: `MathemaSharp.Core` has its own `Signals.Fft` on the generic `Complex<T>` (1-D); the two should be made one (the kernel is the one verified against numpy). New `Sorting` class: `Sort` (introspective, NaN last ascending and first descending, in place when the lane is contiguous), `ArgSort` (stable, also descending) and `SearchSorted` (left or right). Real element types, plus `SortComplex`/`ArgSortComplex`/`SearchSortedComplex` for `Complex` in NumPy's lexicographic order (real part, then imaginary, NaN cases last): .NET 11 gives `Complex` generic arithmetic (`INumberBase`) but no ordering, so the order is defined here. New `Products` class: `MatMul` (row-major, left-to-right accumulation in the type's own arithmetic, any `INumberBase`: integers, Half, float, double, Complex), `Covariance` (NumPy's steps: pairwise or sequential means, centred rows, product, reciprocal of max(n - ddof, 0)) and `Correlation` (divide by the two standard deviations, clip to [-1, 1]). NDSharp runs the whole `nan*` family on them (`NanPolicy.Omit`). `GradientScheme` (SecondOrder for NumPy, Central for MATLAB/Octave) picks the formula over non-uniform positions.

`Statistics` tests (37 cases): each quantile method against values worked out by hand from its definition, ends equal to min and max, lane layouts
(probability-major output), NaN policies, `Decimal128` and `float`, histogram edge cases, trapezoid and gradient against closed forms. Not verified: agreement of every
quantile method with real NumPy and Octave on a corpus (neither the kernels nor the adapters are connected yet); the `Mode` NaN rule for `Propagate`.

Not done in step 2: covariance/correlation, a selection-based median and quantile (they sort a copy), integer element types for mean/min/max/median, complex
ordering, `nan*` aliases, multi-axis reductions, adapters for the new `Statistics` kernels in MatSharp (`quantile`, `prctile`, `mode`, `trapz`, `gradient`, `histc`) and PySharp
(`percentile`, `quantile`, `trapezoid`, `gradient`, `histogram`). The kernels are not in `MathemaSharp.Core`'s namespace on purpose.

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


MathemaSharp is the code and the name of the packages; **MàthemaSharp** is the brand. Objective: a modular mathematics library based on Generic Math, with .NET 11 and support for the new Decimal32/64/128 where compatible with the algorithms.

This roadmap replaces the previous aggregated items that gave migration and verification of the notebooks as completed. A successful build does not prove that every API supports every format.

## Consolidated common-core review delivery — 2026-11-01

Consolidation gate 33/33 at 20261101-133722 (no images): solution 541 passed / Core 234,
C#/F# 624 rows, MatSharp 175, NDSharp core 473, PySharp 1546 passed / 13 skipped.
PySharp cancellation work is now reviewed and committed as 9765f45, with original
patches preserved; no implicit uncommitted fix is required. Final source heads and
committed-source acceptance evidence are in the authorized-final reviewer bundle.
The prior 20261101-120319 failed gate is retained, historical, not waived.
Full common-core work is incomplete: step 0 scoped, 1/1b partial, 2–7 unimplemented
by this work. The complete remaining-work/design-review matrix is in ScienceSharp
language-common-core README. No publication or fresh-machine release claim.

## Earlier common-core F# runner tranche

FirstF# project added as source-onlycorpus runner withC# processintegration test.
624 rows agree oncurrentWindows runtime;baseline solution540 tests,after541(allpass),
Core234 unchanged. No publicF#package/unitsofmeasure;no Coreproductionchange/versionbump.
Full post-F#ecosystem gate failed (20261101-120319):MathemaSharp541passed including
F#test,but twoPySharp FastAPI/anyio tests fail with Task.cancelling missing. build-test/
pysharp-trx fail;skip-report correctly rejects thefailedTRX. 30othersteps pass. Nofailure
waived;consolidation stopped pending separatePySharp async diagnosis. Cross-platform/
reference work remains pending.

## Earlier common-core physical API — three derived formulas

R/F/hbar regenerated from exactSIinputs,not truncatedNISTvalues. ExactdecimalR/F,
100digithbar stable160/200,formula/precision metadata. Core226 baseline,234 after;
catalog13,old10sourceentries preserved. Core sourcepreview.19,no package. Fullgate
passed33/33 with --no-images (20261101-080517),Core234/234;API output updated.
Remainingderived/measured/non-SI/F# andcommoncorework pending.

## Earlier common-core physical API — first measured subset

G/alpha/mu0 added fromNIST withstandarduncertainty. Core219 baseline,226 after;
catalog10(7exactSI/3measured),old7 source fields/assertions preserved. Sourcepreview.18,
no package. Measuredmu0 not treatedasexact;underflowinguncertainty rejected. Fullgate
passed33/33 with --no-images (20261101-072631),Core226/226;API output updated.
Remainingmeasured/exactderivedcatalog,non-SI/F# andcommoncorework pending.

## Earlier common-core physical API — seven SI definitions

Seven SI-defining records generated directly from verified raw/structured source,
with typedGet andbinary64 facades. Core210 baseline,219 after;Core sourcepreview.17.
Finite/nonzero representability checked;sourceExactSi distinct fromformatrounding.
No package. Post-SI API gate passed33/33 with --no-images (20261101-065718),
Core219/219;generated API output updated. Measured/exact-derived catalogs,non-SI
conversion,F# andremainingcommon-core work remain pending.

## Earlier common-core physical dimension subset

SiDimensions/SiUnitDimensions added for coherentSI only. Core183 baseline,210 after;
pinned CODATA source coverage293 supported/62 explicitlyunsupported rows. Report
external,unknown vectors null. Core source preview.16;no package. Post-dimension
gate passed33/33 with --no-images (20261101-004757),Core210/210;API output updated.
Non-SI/scale conversion andtyped physical definitions remain pending.

## Earlier common-core physical source — CODATA2022 import

NIST source imported with pinned checksum:355 records,81 exact markers,62 truncated
printed values. Parser/schema/malformed/edition tests:Core173 baseline,183 after.
Core source preview.15,no package. Repeat import deterministic; raw bytes external,
structured source generated under ops/data. Post-import gate passed33/33 with
--no-images (20261031-234405),Core183/183;API notebook output updated. Physical typed
catalog,SI vector parsing,exact-derived recomputation andF# remain pending.

## Earlier common-core step 1 — mathematical metadata subset

ConstantDefinition/ConstantStatus and MathematicalConstants immutable catalog added.
Thirteen generated mathematical records,exact ordinal lookup and Value<T>() conversion.
Core164 baseline,173 after (9 new tests);source preview.14. Numeric references
preserved. Full post-metadata gate passed33/33 with --no-images (20261031-225534),
Core173/173;API notebook generated declarations updated. Physical SI/CODATA catalogs
and remaining common-core work pending. Mathematical SourceDate null;no measurement data fabricated.

## Earlier common-core step 1 — mathematical value family

EulerGamma/GoldenRatio/Catalan/Apery added: all13 mathematical values listed in
COMMON-CORE3.3 now present,78 format references,Core164/164 before/after. Old9
records preserved,generated hashes reproducible. Source Core preview.13; no package.
Latest combined gate passed33/33 with --no-images (20261031-221915);Core164/164,
generated API output includes all13 fields. Definition metadata,physical constants,
F# and remaining scalar/complex/reference work remain pending. Not full step1 completion.

## Earlier common-core step 1 — base-logarithm constants

Sqrt3/Log2E/Log10E added: nine constants,54 expected format encodings; Core164/164
before/after, existing tests expanded. High-precision formulas precede rounding;
old6 records and generated-file repeatability checked. Core source preview.12,
no package. Combined latest constants gate and full catalog remain pending.

## Earlier common-core step 1 — root/log constants

Sqrt2/Ln2/Ln10 added to generated subset: six constants/36 format references.
Core164/164 baseline and after (existing format tests expanded, no tests removed).
Magnitude-aware decimal reference quantization added; prior three records protected.
Core source preview.11; combined constants gate passed33/33 with --no-images
(20261031-214535), including Core164/164. API notebook generated output updated.
Full catalog and remaining common-core work remain pending.

## Earlier common-core step 1 — first mathematical constants

MathConstants<T> Pi/Tau/E generated from mpmath1.3.0 at100 stable digits (160/200
dps agreement). Six-format independent rounding tests pass: Core158 baseline,
164 after. Core source preview.10; no package. Dependency isolated under external
BuildArtifacts tools with wheel SHA256 verified. Full constants catalog, remaining
mathematical/physical values and post-constant full gate remain pending.

## Earlier common-core step 1 — integral rounding span shape

Floor/Ceiling/Truncate span overloads added. Core baseline150/150, after158/158:
seven-format parity/validation tests plus warmed-double zero-allocation check.
Core source preview.9, no package. Full gate after Round/integral spans passed33/33
with --no-images (20261031-211557); generated API notebook includes five rounding
span overloads. Remaining common-core surface/constants/complex/reference work not complete.

## Earlier common-core step 1 — rounding span shape

Two Round span overloads added, seven formats/all modes tested. Core143 baseline,
150 after. Expanded validation test initially failed six cases due to incorrect
universal huge-digits exception expectation; direct BCL probe verified IEEE One
returns unchanged and decimal throws. Corrected only that new expectation with
evidence; no tolerance changes. Source Core preview.8; gate after Round spans pending.

## Earlier common-core step 1 — elementary span shape

Sqrt/Exp/Log span overloads added with six-format parity/domain/in-place validation
and warmed-double allocation check. Baseline136/136, after143/143; Core source
preview.7, no package. Shared validation reused. Full gate after both span tranches
passed33/33 with --no-images (20261031-191731). Generated API notebook lists all six
span overloads. Complex shapes and remaining step1 surface/constants/reference work
are pending.

## Earlier common-core step 1 — trigonometric span shape

Three span overloads added; baselineCore129/129, six-type tests135/135, after
allocation test136/136. Source Core preview.6, no package. Exact scalar bits,
in-place and pre-write bounds/overlap validation verified. No complex overloads
or language builtin migration. Full gate after span change remains pending.

## Earlier common-core step 1 — first independent double corpus

40 finite Sqrt/Exp/Log references generated via Python decimal at 100/200 digits;
stable binary64 bits required. Maximum measured 0 ULP for each function, sample
acceptance threshold 1 ULP. Core baseline 126/126, after 129/129. Generator and
report tool committed; report external. No production API changes or packages.
Mpmath unavailable; trig and remaining types lack external accuracy corpus.
Full gate after this test/tool tranche failed at build-test (20261031-153903):
MatSharp AssertTreatsNaNAsEqualAndChecksClassWithoutTolerance received an unexpected
singular-matrix warning; 32 other steps passed and Core 129/129 passed. Unchanged
MatSharp rerun passed 166/166, but no root-cause correction is established. Consolidation
is blocked, not waived; shared static warning sink (MatSharp M-1) is a candidate.
Step1 is not complete.

## Earlier common-core step 1 — elementary forwards added

Sqrt/Exp/Log scalar forwards added with six IEEE format tests. Core baseline
120/120, after 126/126; source version 0.2.1-net11-preview.5. No new package.
Full gate after trig/elementary additions passed 33/33 with --no-images
(report 20261031-133944). Generated API notebook now lists all six added forwards.
External accuracy corpus, remaining scalar surface/constants and language migration
are pending. Step1 is not complete.

## Earlier common-core step 1 — trigonometric forwards added

Sin/Cos/Tan now implemented in the scalar facade; Core Release baseline 114/114,
after six format tests 120/120. Source Core version 0.2.1-net11-preview.4. No new
package, language builtin migration or external accuracy corpus. Gate after this
trigonometric tranche remains pending; prior rounding gate below is historical.

## Common-core step 1 — integral scalar forwards added

Floor/Ceiling/Truncate implemented with seven additional format tests: baseline
107/107, after 114/114, zero failures/skips. Source Core version is now
0.2.1-net11-preview.3; no package produced. Full ecosystem gate after scalar changes
passed 33/33 with --no-images (20261031-094510). Remaining step-1 APIs and reference
work are still pending; no cross-platform arithmetic reproducibility is certified.

## Earlier common-core step 1 — scalar Round only (source branch)

Two GenericMath.Round overloads and explicit RoundingMode implemented in Core;
source version 0.2.1-net11-preview.2, no package produced. Baseline Core 100/100,
after seven format tests 107/107. Half, float, double, Decimal32/64/128 and decimal
verified on Windows; special IEEE values and all five policies covered.
Step 1 remains open: other scalar functions, constants, span/complex surface,
mpmath/reference corpus, adapters and full post-change ecosystem gate are pending.
Earlier common-core documentation saying no scalar layer exists predates this branch.

## Current roadmap — updated state

This section prevails over all the historical tables and counts reported further on. It does not attribute to the latest changes a complete baseline that has not yet been rerun. Performance optimisations postponed: first correctness, contracts, notebooks, interoperability and distribution.

### Baseline reconfirmed — 2026-10-29

`--no-images` gate rerun without code changes: 31 steps plus `skip-report`, all exit 0, report `D:\Dev\BuildArtifacts\ecosystem-validation\20261028-230541`. PySharp: 1507 passed, 0 failed, 13 suspended (12 PostgreSQL unreachable, 1 opt-in pretrained download); the suspended ones are not counted as passed. `PlotSharp.Tests` reverified separately: 227/227. The gate takes over 10 minutes: run it at the consolidation points. The repository has been under git since 2026-10-29 (baseline commit `13341d3`). This reconfirmation prevails over the baseline `20261028-215324` below, which remains valid as history. The perimeter and the leftovers of the graphics consolidation are in `Science`'s `ROADMAP.md` (R01–R16).

### Previous complete baseline — NDSharp filled sampler/bands

Gate --no-images D:\Dev\BuildArtifacts\ecosystem-validation\20261028-215324: 31/31 exit0 after the latest extractions. Solution build/test/audit, isolated package and source kernels, lines/bands notebook, browser/UI/cancellation and complete numerical selftest rerun. Shared suite227 cases, ND19 and compatibility fixtures/queries reconfirmed in the gate; suspended tests and warnings remain declared.
Zero new review files/screenshots, notebook output PNGs embedded as expected and QA encoding in memory. no-images folders only JSON, recent reports/policy verified and archived. It prevails over the notes of full gate not rerun. D03 remains partial (palette/alpha/Skia/other categories/consumers/distribution), complete accessibility and native JupyterSharp not certified. No release.

### Previous targeted verification — contourf band selection

ContourBands delegated by DrawFilled: indices/inclusive edges and duplicates preserved, external/non-finite without a band, singleton without bands. Snapshot of finite non-decreasing levels, midpoint normalisation with the original order and non-reassociated overflow. Palette/alpha/bitmap/Skia remain ND.
Build/suite shared227/227, ND19/19 green; kernel source rebuilt, ContourBands metadata verified and lines/bands320×240 notebook rechecked. Zero review image files; known kernel warnings visible. Not a full gate/publication, D03 partial and the previous complete baseline31 to be reconfirmed.

### Previous verification — NDSharp filled-contour sampler

Only the physical Sample shared in RectilinearFieldSampler: binary search and four terms unchanged, 81 queries frozen before the change and all equal. Snapshot of axes/data, increasing/finite axes min2×2, consistent shape/finite queries; non-finite data propagate. Mutation during draw and invalid inputs not guaranteed. Separate descending line-contours not modified; bands/palette/alpha/Skia local.
Build and suite shared211/211, NDSharp.Plot19/19 passed. Kernel source-plots rebuilt, new sampler metadata verified and the real lines/bands notebook produces two embedded PNGs320×240; no review file/screenshot. Pre-existing kernel warnings remain. Not a new full gate or release; previous baseline31 to be reconfirmed.

### Previous complete baseline — NDSharp contour in the real kernel

Gate --no-images D:\Dev\BuildArtifacts\ecosystem-validation\20261028-203820: 31/31 steps exit0 after the new notebook and source profile. Default package kernel build and separate source variant, new DLL metadata verified, notebook really run with JupyterNet/PySharp on .NET11. Lines and bands: two embedded PNG320×240 outputs, not review/screenshot files. Recent report archived together with the other JSON/logs.
Before, the binding still used the previous NDSharp.Plot package: introduced the opt-in ScienceUseSourcePlots, compatible default and kernel-source-plots distinct from kernel. Notebook under NDSharp/pysharp because Ecosystem is reserved for the JupyterSharp pilots; test not weakened. Two new tests, Core100/100 verified separately and in the gate; pre-existing PySharp warnings not suppressed.
This baseline prevails over the previous non-full-gate notes. D03 remains partial (contourf/styles/Skia/other consumers/distribution), native JupyterSharp and CPython pixel-oracle not demonstrated. No publication.

### Previous targeted verification — NDSharp contour-line migration

Geometry of ContourArtist.DrawLines effectively delegated to PlotSharp.RectilinearContours and the common kernel. Distinct conventions preserved: ND uses physical/non-uniform coordinates, forward top/left edges, null segments and skip of the non-finite corner sum; the index-based core keeps its own convention/default/mask/bounds. Levels, Skia/paint/Axes and ND contourf not modified.
New reference NDSharp.Plot→PlotSharp; build and e18/18 ND tests passed, shared204/204 passed with geometry compared exactly with pre-migration arithmetic. No image. Hashes/deps report updated with geometry delegated/family incomplete. Not a new full gate, end-to-end notebook or publication; D03 now partial, previous complete baseline distinct.

### Previous verification — NDSharp.Plot inventory

Active source NDSharp/src/NDSharp.Plot inspected, not snapshot: net11.0, NDSharp + Skia/native3.119.0, Figure/Axes/Artists and DejaVu fonts. Hashes/dependencies report in ops/inventory/ndsharp-plot-contract.json. Only the linear contour geometry is a candidate, which uses physical/non-uniform Xs/Ys, skip of non-finite cells and suppression of extreme levels; not a global conversion of PlotSharp indices.
Four baseline tests added without renderer changes, PNG in memory only. Build and NDSharp.Plot18/18 suite passed, inventory tool compiled/run. Contourf/AutoLevels/Ticks/styles/Skia/raster must stay separate until verified. No migration/PlotSharp dependency/image/publication, not a new full gate.

### Previous complete baseline — after FieldPlot consolidation

ops/ValidateEcosystem.cs -- --no-images, D:\Dev\BuildArtifacts\ecosystem-validation\20261028-185732: 29/29 steps exit 0. All the verifications of solution, audit, notebooks/pilots, CLI/Web, calculator/mobile UI, quadro/whistle cancellation, complete original numerical selftest, in-memory raster and browser rerun after the extractions. No skip of the checks, suspended tests always declared in the suites/TRX.
FieldPlot renderer now source-shared with the Navier facade; structural/pixel fixtures and PlotSharp suite198 cases reconfirmed in the gate. Notebook outputs updated; no new review image/screenshot. Three *no-images folders contain only JSON; seven recent reports/image policy verified and archived with logs.
This baseline prevails over the previous notes of gate not rerun. It does not close all the families, Navier/original notebook consumers, complete accessibility, licences or distribution. No package published/overwritten.

### Previous targeted verification — shared FieldPlot assembly

Charts.NodeFieldPlot composes header/styles and consolidated components; Navier keeps FieldPlotOptions/signature through a facade and removes unused private helpers. Numerics/scenario/UI not moved; cell-based Heatmap distinct. Four production outputs frozen before: structural markup and RGB pixel hashes coincide (only GUID and PNG normalised in the comparison).
New overlay validation same-shape, contour0–32, finite obstacles/radius≥0, out-of-contract input incompatibilities declared. Build/suite PlotSharp198/198 passed; Web Release/quadro/smoke --no-images rechecked. Zero images, not a new full gate or release. D02 still requires overall verification/notebook consumers/licences; full29 baseline to be reconfirmed.

### Previous verification — node frame/projection

NodeFieldLayout shared for proportions/margins, colorbar position and contour X/Y. Math.Round height to-even, bottom origin and fractional indices preserved, not cell-centre; finite extrapolations not clipped. Create validates shape min2×2/max100k, width/height1–10000 and collapses before the raster.
Build/suite PlotSharp 192/192 passed, previous fixtures and new corner/rounding/proportions; Web Release/quadro/smoke --no-images rechecked, zero images. FieldPlot assembly/header/styles remain local. Not a new full gate, benchmark or publication; previous complete baseline to be reconfirmed.

### Previous targeted verification — gradient colorbar

Navier colorbar fragment shared in GradientColorbar: k/10 samples, 3 ticks, rect/gradient/anchor/escaping preserved, including the legacy integer half height. Three production markups frozen before the migration coincide, normalised only for GUIDs. Default striped Heatmap unchanged; inputs validated (finite limits/projection, #RRGGBB colours).
Build/suite PlotSharp 178/178 passed, Web Release/quadro/smoke --no-images rechecked. Zero images and no full gate/publication. FieldPlot positioning/frame and contour projection still local, D02 partial. Full29 baseline earlier than the latest extractions to be reconfirmed.

### Previous targeted verification — Navier arrow geometry

NodeVectorOverlay vector geometry shared with global normalisation, stride/threshold/node projection and legacy open heads. Previous Heatmap quiver unchanged; style and frame local. Four FieldPlot paths frozen before the migration coincide. New explicit finite/max100k/shapes/stride/projection validation, previously unvalidated inputs not guaranteed.
Build and PlotSharp suite 168/168 passed: four directions, unsampled maximum, zero/threshold, unchanged inputs and real pressure report. Web Release/quadro and smoke --no-images rechecked, zero images. Not a new full gate or benchmark, no publication. Contour projection/colorbar rendering and complete D02 remain open; full29 baseline to be reconfirmed.

### Previous targeted verification — field colour limits

Min/max, floor-index percentiles, symmetry and legacy min+1 fallback shared in FieldColorLimits.Resolve; ColorScale constant default unchanged. Eight fixtures from the original FieldPlot labels frozen before the migration. NaN omitted; all-NaN with explicit limits supported. Resolve now rejects out-of-contract inputs (empty/max100k, infinity/±1e12, clip [0,0.5], inverted limits); behaviour of previously unvalidated inputs not guaranteed. Direct legacy normalisation keeps the callers' arithmetic.
Build and PlotSharp suite 154/154 passed, including zero/symmetry, clipping, near-constants, NaN and expanded edge. Web Release/quadro/smoke adoption --no-images rechecked, zero images. Not a new full gate/publication; layout/projection/colorbar rendering/arrows local. 29-step complete baseline earlier than the latest extractions, to be reconfirmed.

### Previous targeted verification — bilinear RGB sampling

Node sampler shared in PlotSharp, Navier FieldToPng facade keeps normalisation/ColorMap and grey mask. Original pixel centres, top-down orientation and bilinear order preserved; fields min 2×2 explicit, callback handles non-finite values, masks in sample coordinates with required colour.
Build and PlotSharp suite 138/138 passed, including frozen PNG fixtures (scanline/dimensions always, compressed hashes on the recorded platform) and sampler cases. Web Release and quadro smoke rechecked, no image or complete benchmark. Normalisation/projection/colorbar/arrows remain local, D02 partial.
Not a new full gate or release; the 29-step complete baseline is earlier than the latest extractions and must be reconfirmed.

### Previous targeted verification — RGB PNG encoder

Only RGB8/filter-0 encoding shared in PlotSharp: Navier keeps sampling/masking and the FieldToPng signature, delegates chunk/CRC/ZLib and uses anti-overflow buffer sizing. Three pre-encoder fixtures frozen as raw hex/hash, not images. Tests always compare scanline/dimensions/CRC, compressed hashes on the recorded runtime/OS; invalid inputs and concurrency verified. Not a complete raster backend.
Build and PlotSharp suite 127/127 passed; Web Release built, quadro with two cycles and adoption smoke --no-images exit 0. No review image or complete benchmark. The 29-step baseline is earlier than contour/palette/encoder and not reconfirmed on all these latest changes. Projection, sampling, normalisation/colorbar/arrows remain local; no publication.

### Previous targeted verification — shared RGB palettes

Immutable ColorPalette centralises RGB with 4/8/9-stop presets; PlotSharp default 4 and Navier 8/9 remain distinct. Historical spacing/truncation preserved, ColorMap facade keeps legacy NaN/infinity, shared API strict on non-finite. PNG/normalisation/colorbar/projection/arrows not migrated.
Before the change: 323 inputs and hashes of the two sources frozen in ops/compatibility/palette-baseline.json, including adjacent stops and colorbar samples. Extension allowed only before the change with matching hashes; fixture copied into the tests, not regenerated. All three palettes coincide on the expected bytes.
Build and PlotSharp suite 117/117 passed; Web Release built and quadro smoke exit 0 with two cycles. No image, new full gate or publication. 29-step complete baseline earlier than contour/palette, to be reconfirmed before attributing it to the whole working tree.

### Previous targeted verification — NavierStokes contour geometry

Only MarchingSquares consolidated: Navier tuple facade → PlotSharp core with a compatibility mode for null segments at the vertices. Coordinates, row order and fixed saddle pairing preserved; previous core default unchanged. Explicit core limits (non-empty field, max100000 samples, finite/level ±1e12) applied, without a promise of compatibility for unbounded inputs. Segments buffered per level.
PlotSharp build and suite 109/109 successful: 16 binary configurations compared with expected geometry, equality, rectangular coordinates, limits and exact SVG path. Web Release built, --quadro rechecked with two cycles, exit 0. No image and no full gate rerun after this change to the graphics kernel.
PNG, FieldPlot/projection, colorbar and arrows remain local; D02 partial and no publication. The 29-step complete baseline below is earlier and must be reconfirmed before attributing it to these latest changes.

### Previous complete verification — consolidation without new images

`ops/ValidateEcosystem.cs -- --no-images`, report D:\Dev\BuildArtifacts\ecosystem-validation\20261028-150530: 29/29 steps exit 0 after all the changes. Build/test, audit, notebooks, NuGet pilot, CLI/Web, calculator/mobile UI, quadro/whistle cancellation and complete numerical selftest rerun. No verification skipped or failure ignored; suspended tests still recorded in the suites/TRX.
The mode prevents saving of screenshots and SVG/PNG in the three visual tools, but keeps in-memory rasterisation/PNG encoding and real XML/DOM/browser checks. Only JSON in the *no-images folders; notebook outputs updated, old images preserved and not declared regenerated. Any temporary images needed by the tests are not suppressed.
Six image-policy tests and ten time-report tests added: operational suite 66/66 verified separately. The gate rejects missing, obsolete/future, malformed reports or with inconsistent SaveImages and archives seven recent JSONs together with the logs. Legacy default of the single tools preserved; recommended use with --no-images.
This complete baseline prevails over the previous targeted notes. It does not close distribution, field renderers, other families or complete accessibility; no package published/overwritten and no new manual visual review.

### Previous targeted verification — contrast of support/accent texts

Real CSS measurements in Edge for direct HTML samples on solid backgrounds: accents before 4.05–4.30:1, muted texts below 4.5. Fix of --accent and --ink-3 of the Web only; SVG series and algorithms not modified. After Web Release build, --mobile exit 0 with 17 samples home/pipe/wind, min about 4.97:1. Layout, keyboard check and calculations keep passing; desktop rechecked, zero images.
Seven new cases of the sRGB contrast calculation: build successful and operational suite 50/50. Report/log in ops/validation/navier-mobile-smoke. Selected texts only, not a complete WCAG audit or of SVG/states/phones; backgrounds with images/gradients and group opacity are unsupported and generate a flag. Future 29-step gate not completely rerun, previous complete baseline distinct.

### Previous targeted verification — controls size and keyboard

Initial measurement min 16 px in the pipe/wind inputs/selects. CSS fix of the NavierStokes Web below 600 px: minimum height 44 px and visible focus. Release build successful; --mobile exit 0 at 360×800: min height 44 px, no document overflow, SVG texts min 11 px; native right arrow updated wind 180→181 km/h, force 1926→1948 N, focus indicator present. Desktop rechecked, exit 0. Zero images and no simulation.
Eight new cases for minimum height: build successful, operational suite 43/43. Report/log in ops/validation/navier-mobile-smoke. Does not certify real touch/hit-testing, contrast, complete accessibility or mobile simulations. Future 29-step gate not completely rerun, previous complete baseline distinct.

### Previous targeted verification — SVG text size and scrolling

Initial measurement of the pipe/wind charts at 360×800: min 5.85 effective px. Local fix in the NavierStokes Web: below 600 px native SVGs/min 560 px in a scrollable container, grid with safe min-width, focusable Chart with name and visible focus. PlotSharp core and data not modified.
Web Release build successful; mobile check exit 0 with min 11 px, no document overflow, keyboard right arrow and end edge of the three charts reached. Desktop pipe/wind rechecked, exit 0. Zero images. Eight new cases of the text-size criterion: build successful and operational suite 35/35 passed. Report/log in ops/validation/navier-mobile-smoke.
The 10 px test threshold is not equivalent to complete readability/accessibility, contrast, screen reader or touch; mobile simulations excluded. Future 29-step gate unchanged and full gate not rerun; previous complete baseline remains distinct.

### Previous targeted verification — narrow viewport, without images

ops/VerifyNavierWeb.cs -- --mobile exit 0, Kestrel+Edge at 360×800: home/pipe/wind, 360 px document without overflow and controls/panels/charts within the horizontal limits. Five pipe controls and three wind, numerical updates verified. No CSS change needed and zero images. Desktop pipe/wind rechecked, exit 0.
Limits validator with eight new xUnit cases (including 1 px tolerance and whole overflow): build successful, operational suite 27/27 passed. Report/log in ops/validation/navier-mobile-smoke. Future 29-step gate compiled, not a new full gate run; previous 25-step complete baseline remains distinct. Does not certify real phones, touch, chart texts, mobile simulations or deployment.

### Previous targeted verification — whistle cancellation, without images

ops/VerifyNavierWeb.cs -- --fischio exit 0: Kestrel/Edge, minimum LBM grid 140×50, two cycles with observed progress, stop and controls restored. --quadro mode rechecked after the sharing of the logic, exit 0. Zero images generated, separate report/log in ops/validation/navier-fischio-smoke.
Two CylinderLbm cancellation/resumption unit tests added: build successful and PlotSharp 98/98 tests passed. No change to the algorithms or the renderers. The gate now plans 28 steps, compilation verified but full gate not rerun (previous 25-step complete baseline remains distinct). Periodicity/Strouhal, convergence/accuracy, mobile, native popups and deployment not certified.

### Previous targeted verification — quadro cancellation

ops/VerifyNavierWeb.cs -- --quadro exit 0: real Kestrel/Edge, grid 31, two cycles with observed progress, parameters disabled during the execution, stop and controls restored. No image generated; log/report in ops/validation/navier-quadro-smoke. Previous pipe/wind parser/calculators rerun, exit 0. Two core cancellation tests added: PlotSharp 96/96 with successful build.
Tool integrated into the gate, now 27 planned steps; full gate not rerun in this tranche (last complete baseline remains the 25-step one). No proof of convergence/accuracy of the simulation, whistle, mobile or deploy. The temporary server is closed by the tool.

### Previous targeted verification — NavierStokes Web, without images

Web Release build successful, Ecosystem.Validation.Tests suite 19/19 (13 new UI parser cases) passed; ops/VerifyNavierWeb.cs exit 0. Real Kestrel server on loopback and Edge: navigation home/pipe/wind, range inputs and Blazor update, shared SVGs and absence of errors. Observed through the DOM: pressure 0.42 → 0.84 bar; force 963 → 3853 → 1926 N for doubled speed and halved area, within the tolerances of the rounded displays.
No image generated. Report/log in ops/validation/navier-web-smoke; server/browser closed by the tool. A possible --screenshot produces a single image. Tool added to the gate: 26 planned steps, **not completely rerun in this tranche**; previous 25-step complete baseline remains distinct. This test does not cover quadro/whistle, mobile, native popups, editorial content or deployment.

### Last previous complete verification — new NavierStokes consumer, 2026-10-28

Complete gate after the changes: `D:\Dev\BuildArtifacts\ecosystem-validation\20261028-104324`, 25/25 steps exit 0. PlotSharp 94/94 tests passed separately (seven new NavierStokes cases); NavierStokes CLI/Web built and the complete original numerical selftest passed. Three linear reports on reduced fixtures verified in Edge and screenshots observed; smoke fixtures are not a proof of regime accuracy.

NavierStokes.Core → PlotSharp for line/scatter through a facade with preserved API. Field/PNG/contour and local utilities remain unchanged and not migrated. New strict validation, clip/layout differences declared and wider Ghia report; Web UI and the article's notebook still to be verified E2E. D02 partial, not completed.

MathemaSharp app inventory: 2 Lab files and 11 Docs .cs/.razor without a local SVG renderer; no fictitious dependencies added. Lab numerical console and Docs Markdown/asset viewer. Lexical scan, not a certification of every asset. D01 remains partial for inventory/API/assets, other families and distribution remain open. No package published or overwritten.

### Previous verification — scenarios and dashboards, 2026-10-28

Gate after all the changes: `D:\Dev\BuildArtifacts\ecosystem-validation\20261028-101452`, 21/21 steps exit 0. MathemaSharp Core: 98/98 verified separately, then reconfirmed in the gate; numerical agreement of the A/D C#/PySharp scenarios protected by the existing tests.

A1 warehouse and D1 photovoltaic migrated: 3/2 SVGs and one KPI group/two answers each. Eight notebooks, 43 SVGs run and XML-validated. The manifest declares the required gap for the warehouse, KPI/quote counts; runner and tests check them. Presentation.csx adds semantic classes without changing styles/texts or introducing host dependencies into PlotSharp.

Edge: 43 individual charts and two HTML-output dashboards assembled at 1280 px desktop width, five tiles/two non-empty answers each and no horizontal overflow. Two full screenshots observed. It does not include markdown, cells, VS Code UI, mobile layout or OS tooltip popup; overlapping targets keep the declared limit. D01 remains partial for apps/other paths, other families still open. No preview published or overwritten.

### Previous verification — STL/tour and manifest, 2026-10-28

Gate after all the changes: `D:\Dev\BuildArtifacts\ecosystem-validation\20261028-075021`, 19/19 steps exit 0. MathemaSharp Core verified separately: 96/96. PlotSharp not modified in this tranche, suite confirmed in the gate. C#/PySharp tour agreement tests active and green.

Migrated TimeSeries/09 (STL/NDSharp, 6 SVGs and tables preserved) and 10 (tour, 5 SVGs); six application notebooks, 38 SVGs really run in JupyterNet and XML-validated. Shared manifest extended with requireTable; the gate automatically generates the migrated steps and runner/tests verify SVGs and required tables. Browser and rasteriser derive the same perimeter from the manifest. Edge verified 38 charts; the 11 new screenshots observed, panels/outliers/legends readable.

D01 remains partial: scenarios, apps and other consumers not all migrated. No complete equivalence of the whole notebook/VS Code or guarantee of individual hit targets in dense charts; OS popups and other families open. Local source-build, no preview package published or overwritten.

### Previous verification — browser and review, 2026-10-28

Gate after all the changes: `D:\Dev\BuildArtifacts\ecosystem-validation\20261028-065717`, 17/17 steps exit 0. PlotSharp 87/87 tests, MathemaSharp Core 94/94, verified separately. New test on the saved browser report, distinct from the real execution.

The rasteriser follows the whole manifest (27 PNGs). The 19 new 06/08 rasters observed; Edge Chromium detected three title/legend collisions on 27 SVGs. Fixed through opt-in SeparateLegendRow, active in IndexedCharts; tooltips added to the stems. Edge rerun: 27/27 with texts in the SVG viewport, no title/text collision, at least one reachable title hit target per chart. Three browser screenshots of the corrected cases observed. Screenshots/report in ops/visual/browser, browser in the gate, requires Edge installed.

Individual reachability of all overlapping targets, native OS popups, VS Code renderer and other browsers not verified. The DOM checks do not replace an exhaustive visual review of the whole UI. Distribution, other families and completion of D01 remain open; no preview published or overwritten.

### Previous tranche — markers and manifest, 2026-10-28

This summary prevails over the historical counts further on. Complete gate: `D:\Dev\BuildArtifacts\ecosystem-validation\20261028-061520`, 16/16 steps exit 0, after all the changes. PlotSharp verified separately: 83/83 tests; MathemaSharp Core: 93/93 tests. PySharp suspended tests still recorded in the TRX, not turned into passed.

Four source-build application notebooks migrated: Core/03 and TimeSeries/06,07,08. Respectively 2/6/6/13 SVGs run in the real JupyterNet host and XML-validated (27 in total); tables preserved. Runner and tests read `ops/migrated-notebooks.json`; smoothing keeps the gap verification. JupyterSharp pilots on packages remain separate.

Clipping of the sample markers fixed through opt-in PreserveBoundaryMarkers: overlay only for finite centres in the closed domain, geometric clip/scales unchanged; legacy core default preserved. IndexedCharts enables the fix. Two regenerated and observed spectra show whole markers at zero and at the maxima. Highlights not modified. Review of 06/08 and browser still open; no promises of tooltip interaction or PNG backend.

D01 MathemaSharp remains partial: four notebooks are not equivalent to a completely migrated family. New APIs only in the local sources, no preview package overwritten or published. The Ecosystem.Validation operational projects remain net10.0; existing scientific libraries net11.0.

### Completed and verified

- [x] net11.0 target for the active projects of the six repositories; .NET 11 RC3 SDK, not GA. Imported snapshots excluded. Exception verified on 2026-10-29: only `Ecosystem.Validation` and `Ecosystem.Validation.Tests` (the gate's operational tools) remain `net10.0`; keeping or migrating is an open decision (R06), not an implicit retargeting.
- [x] MathemaSharp kernels consolidated and validated on multi-format cases and independent oracles: Core, LinearAlgebra, TimeSeries and Quantum.
- [x] NDArray<T>: typed storage, views, slicing, Add broadcasting, Sum, Dot and MatMul; LU/QR/diagnostics bridge without an intermediate double.
- [x] PySharp: Decimal32/64/128 constructors, CLR operators, explicit binding of generic methods, recovery of the twin notebooks and FastAPI/AnyIO compatibility in the tests.
- [x] PySharp: explicit closure of generic CLR types (host-injected List<Decimal128> example), constraints and arity verified. Not equivalent to inference, import of all the generic families or typed NumPy.
- [x] MatSharp: typed real 2D column-major scalars and matrices, indexing, copies, transpose, concatenation and products.
- [x] MatSharp: typed A \\ b through an opt-in adapter: LU on square, QR on overdetermined, multiple RHS columns; tests on the six formats and preservation of 1e-25 in Decimal128. Underdetermined systems explicitly rejected.
- [x] Real JupyterSharp → MathemaSharp FFT → PlotSharp SVG pilot, run through NuGet packages: notebooks/Ecosystem/01-signal-spectrum.ipynb.
- [x] Preview packages generated in the common feed without overwriting; isolated consumer verified also on the latest PySharp APIs and on the MatSharp solver.
- [x] Matplotlib defect: center_baseline of the Y ticks fixed; double rounding eliminated in the snippet, CPython golden unchanged and unrounded test added.
- [x] NuGet audit of the six solutions and repeatable gate with non-zero exit code on findings/failures. No suppression of the problems.

### Verifications: distinguishing baseline and latest changes

Complete green historical baseline: ops/ValidateEcosystem.cs, report in D:\Dev\BuildArtifacts\ecosystem-validation\20261027-223603. 2624 tests passed, zero failed, 13 PySharp suspended; 24 baseline notebooks, PySharp/MatSharp paths and NuGet pilot verified.

Update 2026-10-28: complete gate rerun after the changes, exit 0 for all nine steps. Report: D:\Dev\BuildArtifacts\ecosystem-validation\20261028-005251. Includes build/test of the six solutions, audit, baseline, PySharp kernel/notebooks, MatSharp notebooks and three pilots. Core.Tests also verified separately: 86/86 passed. Do not reuse the previous total 2624 as the count of the new run; the detailed counts are in the suite logs.

The second Ecosystem notebook is now run and verified in the gate, with a precision-preservation marker for Python/MATLAB. The third pilot `03-indexed-charts.ipynb` loads a shared opt-in facade: Lines/Panels/Stems delegate to PlotSharp, four XML-validated SVGs. Previous outputs cleared by the runner before the execution. xUnit test added on the saved outputs, distinct from the real execution. Legacy renderer kept: no equivalence declared for non-finite gaps, layout/tick/tooltip or visual verification. Complete migration of the consumers still open.

Last complete verification after the following tranche: `D:\Dev\BuildArtifacts\ecosystem-validation\20261028-010433`, 12/12 steps exit 0. First application migration: Core/03 uses the PlotSharp bootstrap, two SVGs run in JupyterNet and XML-validated, previous outputs cleared. A dedicated test protects bootstrap/output. MathemaSharp solution also verified separately: 320 tests passed (87 Core and 6 new TRX parser tests included), zero failed/suspended. PySharp: 1507 passed, 13 suspended; report regenerable and kept in the gate. Of the 13 suspended, 12 require a reachable PostgreSQL and one theory requires an opt-in pretrained download. Do not declare the migration of the families or the visual verification completed.

### P0 — close the current tranche

- [x] Run notebooks/Ecosystem/02-typed-language-interop.ipynb and verify references/outputs.
- [x] Second and third pilot in the gate; tests on the saved outputs distinct from the real execution.
- [ ] Complete the API inventory; Usage already contains PySharp generic types and the MatSharp typed solver.
- [x] Rerun the complete gate after these changes: all twelve steps exit 0.
- [x] Register of the reasons of the suspended tests, regenerated from a fresh TRX in every gate; no suspended test deleted or counted as passed.
- [ ] Verify the consistency of the assembly/kernel versions with respect to the packages, without reusing obsolete outputs.

### P1 — complete interoperability and Generic Math

- [ ] PySharp: import/selection of the generic type families, controlled inference, typed arrays and NDArray<T> integration.
- [ ] PySharp: explicit strategy for Span/byref, numerical conversions and typed NumPy; no promises of universal marshalling.
- [ ] MatSharp: typed complex numbers, N-D arrays, exact large integer literals; normalise the name GenericScalar<T>, now also used for matrices.
- [ ] MatSharp: underdetermined/minimum-norm systems and further solver contracts; keep matrix division distinct from element-wise division.
- [ ] NDSharp: runtime/typed cohabitation, checked conversions, complex numbers, batched products and adapters to the shared algorithms.
- [ ] FFT/eig, wavelets and imported distributions: migration by family and tests, avoiding duplication of the kernels in NDSharp.
- [ ] Python AST: complete nodes, visitor, validation and semantics of compile/exec/eval within the declared limits.

### P2 — shared visualisation and execution

- [ ] Migrate the duplicated renderers to PlotSharp by category, keeping compatibility and tests before removing the previous code.
- [ ] Decimal adapters: normalisation in the type before the graphical projection; the first pilot intentionally uses double.
- [ ] Verify native PySharp and MatSharp plugins in JupyterSharp. The C# embedding notebooks are not this proof.
- [ ] Update loaders and application notebooks to distribution through packages, without graphics dependencies in the mathematics kernels.

### P3 — numerical coverage and documentation

- [ ] API-by-API inventory of constraints, verified types, precision and residual conversions.
- [ ] Contracts: domain, overflow, tolerances, mutability/copies/views, representability and cost of the diagnostics.
- [ ] Extend oracles to Half/Decimal32 and further matrices/signals/tails; do not confuse residual and accuracy of the solution.
- [ ] Complete Usage/Reference per library and rerun the notebooks not included in the current selection.
- [ ] Portal: formulas, compiled CSS, MàthemaSharp logo, accessibility, responsive and print verified in the browser.

### P4 — release and operations

- [ ] Reproducible CI, RC/GA policy, metadata/licences and API compatibility of the packages.
- [ ] Make the runners and the versioning manifest-driven: the current scripts still have fixed versions and paths.
- [ ] Audit of projects outside the solution, tools and old packages; application/runtime security distinct from the NuGet audit.
- [ ] Document the update and retirement of the old previews, without indiscriminate deletions or overwrites.

### P5 — performance, explicitly after

- [ ] Reduction of Bluestein allocations, workspace, caching, SIMD and parallelism only after functional stabilisation.
- [ ] Reliable out-of-process benchmarks, comparisons per format, memory and cost of diagnostics/Solve.
- [ ] BLAS/GPU only as separate objectives, without universal speed guarantees.

## Previous picture — historical, not current state

The following tables and checkboxes keep the states of the previous tranches and may contain items that are superseded today. Refer exclusively to the current roadmap above for priorities and completion.

### State of the libraries

| Library/project | Verified state | Limits and open work |
|---|---|---|
| MathemaSharp.Core | Generic Math, precision, DFT and radix-2/Bluestein FFT/IFFT; FFT notebooks and oracles | FFT only in the sources, not in the 0.2.0 packages; widen oracles and contracts |
| MathemaSharp.LinearAlgebra | Matrices, norms, QR/least squares, LU, inverse and diagnostics; multi-format and Hilbert tests | No general SVD/Cholesky or general eigenvalues; conditioning estimate not certified, no refinement |
| MathemaSharp.TimeSeries | Consolidated generic kernels, forecasting and statistics; selected C# notebooks run | Lanczos does not guarantee 34 digits; default Gaussians from double; scenarios and PySharp comparisons not closed |
| MathemaSharp.Quantum | Complex<T>, norm, normalisation, eigenstates, 2x2 Hermitian, MatrixExp; independent oracles | Taylor/scaling-squaring not guaranteed on every matrix; extend extreme cases and dimensionality |
| NDSharp.Mathema | Improved runtime bridge and typed towards LU/QR/diagnostics; 16 tests also via the 0.2.0 package | Runtime path towards NDArray still float64; runtime and generic types separate; local dependency on the sibling repository in the sources |
| NDSharp | NDArray<T>: storage, views, slicing, Add broadcasting, Sum, Dot, MatMul; complete suite 563 tests at the last verification | Not a complete conversion: FFT/eig/wavelet/distributions and runtime APIs not migrated; no batched MatMul; target net10.0 |
| PlotSharp | Last verification: build successful, 70 tests; library, Gallery, Inventory present | Reassess the state of the dedicated session; MathemaSharp/JupyterSharp integration and migration of the charts not verified here |
| MatSharp | Double and typed real 2D column-major matrices, NDSharp 2.8.0 and LinearAlgebra bridge; GenericScalar<T> now includes matrix storage, concatenation, broadcast, products, transpose and assignment; build without warnings and 130 tests passed; Decimal128 notebook run | Typed solver, complex numbers, N-D, large exact literals and packaging open; Plot remains NDSharp.Plot; C# embedding notebook, not a MATLAB kernel. Name GenericScalar<T> to normalise because it now also contains matrices |
| JupyterSharp | Last verification: build successful, 44 tests, 60 warnings | Classify warnings; the MathemaSharp runner still uses the JupyterNet tool: not proof of integration with JupyterSharp |
| Docs portal | Interactive Blazor Server, Markdown, navigation and CSS; existing tests | Tailwind CDN, formulas, accessibility and visual verification to complete |

State updated after the migration: all the active projects of the six repositories target net11.0 (SDK RC3). MathemaSharp: 310 tests passed, none suspended; baseline of 24 notebooks, plus PySharp paths and MatSharp embedding rerun. MathemaSharp 0.2.1-net11-preview.1 packages include the FFTs; NDSharp 2.8.1-net11-preview.1. JupyterSharp 0.3.1-net11-preview.2; PySharp/Pyodbc 2.5.1-net11-preview.2 fix cryptographic dependencies. PySharp: 1503 passed, 1 failed (Matplotlib layout), 13 suspended. NuGet audit of the six solutions without vulnerabilities found from the current sources. This summary and NET11-MIGRATION.md prevail over the historical limits/versions reported in the table.

### Open points — priority before performance

- [ ] Update API inventory/constraints and native coverage per type after the new typed APIs and FFT; avoid global declarations of support.
- [ ] API-by-API contracts: precision, overflow, domain, mutability/copies/views, tolerances and memory costs.
- [x] .NET 11 preview packages generated in the common feed without overwriting; FFT/IFFT and bridge verified in an isolated NuGet consumer.
- [x] Repeatable NuGet audit of the six solutions, with non-zero exit code on findings/errors: `dotnet run --file ops/AuditSciencePackages.cs`.
- [ ] Fix the Matplotlib layout P5_layout, without altering the golden confirmed by CPython.
- [ ] Extend the audit to projects outside the solution and consumers of the tool packages; the previous previews in the feed remain historical.
- [ ] Metadata and licences of the MathemaSharp packages; eliminate obsolete Numbers descriptions, establish versioning and API compatibility.
- [ ] Make the release repeatable: the current operational scripts contain fixed versions and paths; avoid silent repack of the same version.
- [ ] CI and fixed SDK/runtime, RC/stable policy, residual net10.0 targets made explicit.
- [ ] Rerun the NuGet consumer mode when the packages change; keep it separate from the tests on the sources.
- [ ] Oracles on further families of signals/matrices and large lengths; Half/Decimal32 not included in the general mpmath FFT oracles.
- [ ] Extend analysis of conditioning, stability, intermediate overflow and special functions/extreme tails; do not confuse residual with forward error.
- [ ] Reference and Usage updated in every library; other notebooks and scenarios not selected remain unverified.
- [x] PySharp reconnected to the MathemaSharp assemblies: kernel compiled externally, tour and A/D scenarios run in both languages, three agreement tests reactivated and passed. Last BuildAndTest: 304 passed, zero suspended.
- [x] First PySharp precision path: Decimal128Interop in Core, notebook run on .NET 11 with scalar 1+1e-25, CLR array/list and Hermitian Complex<Decimal128>. CLR objects preserved by the existing marshaller, explicit non-generic facade; 307 tests passed, zero suspended.
- [x] First CLR operator dispatch in the PySharp runtime: arithmetic, comparisons and unary; notebook run on the three Decimals with Decimal128 increment 1e-25 and mixed int. Four targeted CLR tests passed, MathemaSharp 308 tests green.
- [x] PySharp builtin module `mathema`: decimal32/64/128 importable, strings/integers/values of the same type, implicit floats rejected. Notebook without local helpers run; 8 targeted PySharp tests green with .NET 11 roll-forward. Requires the .NET 11 runtime to build the IEEE Decimals.
- [x] Explicit binding of CLR methods `method[ClrType](args)`: closure of generics and constraints; MathemaSharp notebook Identity/Determinant2x2/Transpose in Decimal128 run without facades. 12 targeted PySharp tests green; MathemaSharp 309 tests green.
- [ ] Generic inference, construction of generic types, Span/byref parameters, typed numpy and new packages: open. The current binder excludes Span/byref from reflection; do not declare support for all the Generic Math APIs. Floats and different numeric CLR types are not implicitly converted. The general marshalling of decimal/float that existed before was not modified; do not declare universal preservation for any CLR numeric object.
- [ ] Complete PySharp suite and wider regressions of the dispatch: in this tranche only the four new tests and the Decimal notebook were run.
- [ ] NDSharp: decide runtime and typed integration/cohabitation, APIs for the operations still missing, complex numbers, explicit checked conversions; no duplication of the MathemaSharp kernels.
- [ ] NDSharp: FFT/eig, wavelets, distributions and batched products are separate functional work, not completed.
- [x] End-to-end pilot notebook through NuGet: `notebooks/Ecosystem/01-signal-spectrum.ipynb`, real JupyterSharp CLI, MathemaSharp FFT and two PlotSharp SVGs; run and outputs saved. Command: `dotnet run --file ops/RunEcosystemPilot.cs`.
- [x] Ecosystem gate: `dotnet run --file ops/ValidateEcosystem.cs`, external report and no waiver on failures. Last run: audit, baseline, kernel, PySharp/MatSharp notebooks and pilot green; build/test step red because of the PySharp legacy layout.
- [ ] Decimal graphics adapters: the pilot intentionally uses double for data and coordinates; it does not certify the visualisation of Decimal128 differences.
- [ ] Migrate duplicated charts to PlotSharp only after functional verification, keeping the mathematics kernels independent of the renderer.
- [ ] Recheck scripts and configurations of all the repositories for old paths and local outputs; centralised build output does not automatically cover external tools, publish, custom reports and caches.
- [ ] Portal: MàthemaSharp logo, compiled CSS, formulas, responsive, accessibility and print verified in the browser.
- [ ] Sources of the methods and boundary between implemented APIs and purely conceptual models.

### Performance — explicitly after

- [ ] Reduce Bluestein buffers/allocations and evaluate workspace reuse, caching, SIMD or parallelism only after contracts and tests.
- [ ] Out-of-process benchmarks on .NET 11 recognised by the toolchain; the current measurements are in-process ShortRun on double, not definitive.
- [ ] Comparisons per type and kernel, cost of diagnostics vs Solve, scalability, memory and real scenarios.
- [ ] Evaluate BLAS/GPU only as separate objectives; no universal promise of speed.

## Historical state of the initial tranches (see the current picture above)

- [x] Solution, projects, namespaces and references renamed to `MathemaSharp.*`.
- [x] Separate libraries: Core, LinearAlgebra, TimeSeries, Quantum and NDSharp bridge.
- [x] Notebooks organised in the root `notebooks/`, by library.
- [x] Blazor documentation portal with Markdown navigation, images and table styles.
- [x] Linear algebra extracted from TimeSeries; generic LU, solver, determinant and general inverse added with tests.
- [x] Historical patches and rolling-origin evaluation implemented and tested.
- [x] Last verification after the renaming: build without warnings/errors; 124 tests passed, 3 suspended.
- [x] Initial PlotSharp collection: 148 reference copies and provenance manifest. It is not yet a verified active library.
- [ ] All the projects on the same .NET 11 target: some, including the portal, remain net10.0.
- [ ] Complete conversion of the imported NDSharp material.
- [ ] Rerun of the notebooks after moves and renaming; restoration of the 3 suspended tests.
- [x] Graphic logo updated: the renamed file still contained the old name (MàthemaNet); replaced on 2026-10-30 by the ScienceSharp logo set.

## P0 — inventory and reproducible baseline

- [ ] Survey public APIs, constraints, targets, conversions to double and per-type coverage of each library.
- [ ] Classify each API: verified generic, unverified generic, runtime wrapper, to migrate or out of scope.
- [ ] Verify dependencies and licences of the imported snapshots, keeping attributions and provenance.
- [ ] Fix the available .NET 11 SDK/runtime and the policy for preview/stable updates. Migrate the residual targets only when the environment's constraints allow it.
- [ ] Make build and tests reproducible in CI, separating fast tests, integration and notebooks.

**Completion criterion:** API-by-API inventory and green pipeline; no conversion percentage without an explicit denominator.

## P1 — complete the Generic Math core

### LinearAlgebra
- [x] First QR/least squares tranche: normalised system, Hypot norms, unit reflectors, threshold min(4096 epsilon, sqrt(epsilon)), check of finite data and non-representable intermediates. Ten tests added: six formats, scales 1e-200/1e200, Decimal128 coefficient 1e-25 and invalid inputs. Build without warnings/errors, 175 tests passed and 3 suspended.
- [ ] Widen further the tests of products, norms, QR and LU: ill-conditioned matrices, relative errors/residuals and independent oracles; the QR tranche is not a general certification.
- [ ] Convert imported eigenvalues: balancing, Hessenberg and complex QR; document convergence and edge cases.
- [ ] Evaluate Cholesky and SVD as separate tranches, without declaring them available before implementation and tests.
- [ ] Move the algebra tests still hosted in the TimeSeries project into a dedicated project.

### Signals and transforms
- [ ] Decide boundaries and name of the signals module before extracting the kernels.
- [x] Radix-2 FFT/IFFT in Core: DFT comparison and round trip on the six formats, analytic impulse/constant cases, Decimal128 1e-25, input and overflow. Radix-2 path for powers of two, now accompanied by Bluestein; no general certification.
- [x] Bluestein for non-power-of-two lengths: radix-2 convolution, phases reduced with integer arithmetic, five new tests on prime/composite lengths and six formats. FFT notebook updated and run.
- [ ] Independent high-precision FFT oracles on general signals, large lengths and benchmarks. The small analytic cases are not a general certification.
- [x] NuGet bridge 0.2.0: 16 tests run in UsePackagedBridge=true mode with dependencies from the local feed; MathemaSharp.* mapping corrected.
- [ ] Wavelets and filters: conversion of constants, normalisation, boundary conditions and reconstruction.

### Statistics and probability
- [ ] Inventory the imported distributions, generators and special functions.
- [ ] Extract generic kernels without hidden conversions to double; distinguish numerical computation and random source.
- [ ] Tests of moments, quantiles, domain and reproducibility; non-fragile statistical tests.

### NDSharp — conversion resumed on request
- [x] `NDArray<T>` storage with `INumber<T>`, shape, strides, views, slicing and broadcasting.
- [x] Generic Sum, Add, Dot and MatMul without double intermediates.
- [x] Bridge towards the existing LU, QR and diagnostics; verifications on the six formats and Decimal128 1e-25.
- [x] Usage/Reference notebook run and included in the baseline manifest.
- [ ] Complete conversion of the runtime APIs, FFT, wavelets and distributions: not completed.
- [ ] Batched products and optimisations: not implemented.

NDSharp manages arrays and views; MathemaSharp the mathematics kernels. The new container sits alongside the runtime one. The imported snapshots are not automatically converted.

### Non-NDSharp interoperability
- [ ] Document the non-generic wrappers needed by PySharp, separating them from the mathematical APIs.

**Completion criterion:** every migrated kernel has tests on all the declared types, documented errors and comparison with fixtures/oracles. Generic Math does not mean imposing the same constraint on every operation.

### Quantum — consolidation
- [x] Norm with Hypot on the components, Normalize scaled on the maximum finite component. A finite state can be normalised even when its original norm exceeds the type's range.
- [x] Seven NativeStateNormTests tests: six formats, maximum/subnormal amplitudes, preservation of the inputs, zero/NaN/infinity rejected and Decimal128 component 1e-25. Build without warnings/errors, 182 tests passed and 3 suspended.
- [x] Normalised 2×2 Hermitian diagonalisation, Hypot for the radius, fixed 1e-12 threshold removed, eigenvectors without unstable subtractions and orthonormal complement even in degeneracy. Eight native tests: six formats, maximum/subnormal scales, residuals, zero/identity, Decimal128 coupling 1e-25 and input/overflow. Baseline: 190 tests passed, 3 suspended, build without warnings/errors.
- [x] CheckEigenstate: state/operator scaled separately, Rayleigh quotient and residual relative to the operator's Frobenius norm, validation of tolerance/dimensions/components. Seven tests on the six formats: maximum/subnormal amplitudes, small operators, complex eigenvalue and Decimal128 perturbation 1e-25. Baseline: 197 tests passed and 3 suspended.
- [x] MatrixExp: Frobenius with Hypot, explicit copy and scaling by halvings without 2^s, positive Taylor terms required and finite intermediates verified. TimeEvolution validates finite t and positive finite hbar. Eight tests on the six formats: zero, diagonal, large nilpotent, unitary evolution, Decimal128 term 1e-25 and overflow/input. Build green, 205 tests passed and 3 suspended.
- [ ] Validate MatrixExp with oracles and non-normal matrices/extreme scales: 24 terms give no general guarantee, underflow and loss of small terms during the scaling remain possible. Widen the diagonalisation tests to nearly singular matrices and very unbalanced eigenvalues. The global normalisation can lose components below the range of T; the recovery of the small eigenvalue from the determinant was added in the oracle tranche, but does not eliminate every conditioning/underflow problem.

## P2 — notebooks, Usage and Reference

- [x] Four notebooks `notebooks/<Core|LinearAlgebra|TimeSeries|Quantum>/11-consolidation.ipynb` with focused Usage/Reference, checks in T and real outputs on the six formats, run with JupyterNet/.NET 11. Numerical bootstrap without Charts/NDSharp and runner `dotnet msbuild ops/consolidation-notebooks.proj -t:Run`.
- [x] Fixed the solution path in the runner and the compatibility of the path resolution with Windows PowerShell. Four tests added for evidence of the saved outputs (not rerun).
- [x] Four notebooks `12-api-reference.ipynb` run: catalogue from reflection of exported types and declared public members, signatures and constraints. Core 3 types, LinearAlgebra 4 (including diagnostics), Quantum 4, TimeSeries 36 (including Interop wrappers). Runner: `dotnet msbuild ops/reference-notebooks.proj -t:Run`. Four tests for the catalogue outputs; they do not certify the behaviour of the APIs.
- [x] Core 01–05 rerun on .NET 11 RC3 with real outputs: Generic Math, precision, Complex/DFT, SIMD environment and new Decimal/partial parsing. Contracts added to notebooks 01–03, five tests of the saved outputs and selective runner `dotnet msbuild ops/core-notebooks.proj -t:Run`. The performance notebook does not run statistical benchmarks.
- [x] LinearAlgebra/01-lu and Quantum/01-operators rewritten and rerun: contracts, examples with checks, Reference links, real .NET 11 outputs. LU/residual/inverse/reuse, Decimal128 QR; extreme normalisation, eigenstates, density and Decimal128 TimeEvolution with error ≤1e-28 in the specific case. Two tests on the outputs. Runner: `dotnet msbuild ops/algebra-quantum-notebooks.proj -t:Run`.
- [x] C# TimeSeries 06–08 and tour 10: contracts/limits and Reference links added, rerun with real .NET 11 outputs. Runner `dotnet msbuild ops/timeseries-notebooks.proj -t:Run`, top-level selection and PowerShell wildcards. Four tests of the outputs; the tour has at least 24 saved numerical labels.
- [ ] Complete the remaining contracts and end-to-end numerical verifications; scenarios and PySharp not rerun, three comparisons still suspended. 09 (STL + NDSharp bridge) remains excluded as long as NDSharp is parked.

- [ ] Inventory the console examples and transfer the didactic ones into the notebooks; evaluate whether to keep the console only as a harness.
- [ ] For each library create Usage and Reference notebooks with an index of the APIs, constraints, examples, limits and links to the documentation.
- [ ] Rerun notebooks on documented kernels/runtimes and verify relative paths from their actual position.
- [ ] Restore the suspended C#/PySharp comparisons; distinguish executed, structurally valid and unverified notebooks.
- [ ] Prefer versioned packages to references to artifacts for the examples intended for users.
- [ ] Align README, USAGE and ARCHITECTURE with the real state of the modules.

**Completion criterion:** every notebook published as executed is reproducible; every public API is traceable in the Reference.

## P3 — PlotSharp, external dependency in preparation

The standalone project is in `D:\Dev\2027\repos\PlotSharp`; the extraction objectives are in its `OBJECTIVES.md`. The initial collection does not guarantee all the dependencies and does not prove compatibility or compilation.

- [ ] Wait for the inventory, licence verification and first stable API with renderer/tests in PlotSharp.
- [ ] Survey the local Charts implementations and their users before removing code.
- [ ] Integrate PlotSharp in a pilot notebook, then migrate the other examples progressively.
- [ ] Keep the mathematical notebooks in MathemaSharp; the gallery of the charts belongs to PlotSharp.
- [ ] Limit the graphics dependency to the samples and the adapters: the mathematics kernels must not depend on the renderer.
- [ ] Remove Charts duplications only after functional equivalence and visual verification.

**Completion criterion:** migrated examples verified and no graphics dependency introduced into the kernels. NDSharp, JupyterSharp and NavierStokes are updated in authorised tranches in their respective repositories.

## Consolidation started — Core

- [x] NearlyEqual fixed: default tolerance min(4096 epsilon, sqrt(epsilon)), to avoid a default of about 4 on Half. It is a behavioural change for the low-precision formats; use the explicit overload when an application policy is needed.
- [x] Seven NativePrecisionTests tests added: comparisons/special values and small examples Sum, Mean, Kahan, Horner, VectorDot, DFT and HermitianDot on Half, float, double, Decimal32/64/128, with fixtures and comparisons in T.
- [x] Decimal128 test that preserves a difference of 1e-25 in sum/dot product and detects it with an explicit tolerance, without passing through double.
- [x] First TimeSeries tranche: LOESS with centred abscissae, margin 999/1000 computed in T, thresholds tied to epsilon and validation of observations/weights/abscissa.
- [x] Nine NativeLoessTests tests: lines on six formats, Decimal128 trend 1e-25, large indices and invalid inputs. Baseline: build green, 140 tests passed and 3 suspended.
- [x] GARCH variance targeting: grid with integer indices, stationarity margin computed in T and bounded by the predecessor of 1, invalid inputs rejected and finite likelihood required. Seven native tests: recurrence/forecast/reproducible fit on the six formats and wrong inputs. Baseline: 147 tests passed, 3 suspended, build without warnings/errors.
- [x] Simulation: ARMA, random walk, GARCH and VAR overloads with a Func<Random,T> innovation source; the defaults keep double Box-Muller. Nine tests: recurrences and call count on six formats, Decimal128 differences 1e-25, default compared with an explicit legacy source and invalid inputs. Baseline: build green, 156 tests passed, 3 suspended. A high-precision Gaussian RNG was not implemented.
- [x] First SpecialFunctions tranche: Lanczos coefficients and threshold from invariant strings in T with cache, explicit domain/NaN/infinity, identities for LogGamma(1/2,1,2) and Q(1,x), flagging of non-convergence/overflow. Nine tests: identities and recurrences on the six formats, Decimal128 difference 1e-25 in the exponential case, iteration limit and overflow. Baseline: 165 tests passed, 3 suspended, build without warnings/errors.
- [ ] Wider validation of the special functions (extreme tails, independent oracles, quality of the approximation and [0,1] clamp), simulation parameters/overflow of the recurrences and LinearAlgebra/Quantum coverage; also verify the cost of the repeated LOESS validation inside STL.
- [ ] Usage/Reference notebooks and rerun: not run in this tranche.

## Independent validation — first tranche

- [x] mpmath 1.3.0 fixture: 200 working digits, 160 saved, generator independent of MathemaSharp and isolated Python dependency. Versionable fixture in ops/oracles/numerical-reference.json; no Python needed for dotnet test.
- [x] 12 gamma Q cases and 7 LogGamma compared on float/double/Decimal64/Decimal128; chi-square verified for the equivalent parameters with integer degrees. Relative tolerance 0.002 for float and 1e-10 for the others; float underflow explicitly distinguished. Half/Decimal32 not certified on these tails.
- [x] Hilbert 3/5/8: LU and QR compared with an independent solution on double/Decimal128, residuals and determinants. Allowed solution error depends on the conditioning, not a universal tolerance.
- [x] Hilbert12 double limit documented: LU accepts the system with relative residual about 1.31e-16 but maximum error of the solution about 0.00595; QR rejects the numerical rank. The LU threshold was not arbitrarily raised.
- [x] Notebook 13-independent-oracles run, with maximum relative errors on the gamma fixtures about 1.46e-12 double and 2.46e-13 Decimal128; no promise of 34 Lanczos digits.
- [x] Quantum oracles: 5 MatrixExp from mpmath.expm (Jordan 2/3, stiffer and complex case) on float/double/Decimal64/128; 3 Hermitian spectra from eigh on double/Decimal128, including eigenvalues 1e-40. Six numerical tests and a notebook test added.
- [x] Fixed a defect found by the oracles: diagonalisation returned zero on diag(1,1e-40). Diagonals handled directly, eigenvalue subject to cancellation derived from the determinant with FMA and from the other eigenvalue. Notebook Quantum/13 run: maximum scaled MatrixExp error about 1.98e-14 double and 3.38e-32 Decimal128 on the 5 fixtures.
- [x] Opt-in diagnostics LinearSystemDiagnostics.Solve<T>: LU solution, infinity relative residual, normwise backward error, condition/rcond and warning rcond ≤ sqrt(epsilon). n additional solves for the norm of the inverse, without storing it; it is not a cheap iterative condition estimator or a forward certification. Native tests on the six formats and condition against mpmath; notebook LinearAlgebra/13 run and References regenerated.
- [ ] Extend further: harder non-normal matrices, nearly zero determinants, rounded inputs, gamma cases near cancellation/underflow, noisy overdetermined regressions; component-wise diagnostics, refinement and cheap estimate of the conditioning.

## P4 — numerical validation and performance

- [ ] Targeted Decimal32/64/128 tests: precision, conversions, NaN/infinity, rounding, parsing and transcendental functions.
- [ ] Widen Complex<T> tests, relative/absolute errors and extreme cases per algorithm.
- [ ] Direct benchmarks of the formats, FFT, LU and other kernels, without parsing/reflection in the loops.
- [ ] Run reliable BenchmarkDotNet jobs, documenting hardware, SDK/runtime, allocations and configuration.
- [ ] Separate Dry smoke tests from measurements usable for comparisons; no universal promise of speed.

## P5 — deepening and scenarios

- [ ] Apply the already implemented rolling-origin to the refrigerator and photovoltaic scenarios with comparable windows and without leakage.
- [ ] Build scenarios B (compressors), C (aqueduct), E (CNC).
- [ ] Evaluate Diebold-Mariano/Clark-West, conformal prediction, matrix profile, PELT/BOCPD.
- [ ] Extend ARIMA with exact likelihood, Kalman with q/r estimation and RTS smoother, state-space ETS and ARIMA/VAR intervals.
- [ ] Complete the cards of the atlas theories and verify the primary sources; distinguish concepts, baselines and complete models.
- [ ] Update logo and brand in the portal; verify responsive rendering, print, accessibility and formulas.
- [ ] Replace Tailwind CDN with compiled CSS before productive use.

## Automated baseline

- [x] Single command `dotnet msbuild ops/validate.proj -t:Baseline`: Release build, tool restore, 22 explicit notebooks, Release tests and JSON/log report with SDK/runtime and counts. Run successfully: 272 tests passed, 3 suspended; 7 notebooks excluded with reasons.
- [x] BuildAndTest mode records notebooks not executed and FullBaseline=false. Manifest validated by two new tests, no automatic selection of NDSharp/PySharp/scenarios.
- [ ] CI with fixed SDK/runtime and reproducible feeds; statistical benchmarks separate from the functional baseline.

## P6 — release

- [ ] Define versioning, API compatibility and changelog.
- [ ] Verify packaging, licences, metadata and consumption of the packages from a clean external project.
- [ ] Publish/install only on request, after build, tests and verification of the examples.

## Out of scope for these tranches

Complete symbolic algebra, regulatory finance, alternative implementations of the Decimal types, a complete custom INumber, optimised GPU/BLAS and complete Transformers/foundation models. SVD, eigenvalues and FFT are objectives to evaluate/implement, not capabilities already guaranteed.

## Recommended next tranche

1. Update inventory, contracts and documentation to the current code.
2. Release a new local version containing FFT/IFFT and verify it via NuGet.
3. Verify a pilot notebook with JupyterSharp and PlotSharp.

Performance postponed. NDSharp was resumed; complete runtime conversion, general eigenvalues and wavelets remain open. The FFTs in Core are implemented and verified, but not yet in the 0.2.0 packages.

## 2026-11-06 — direction of the dependencies

NDSharp depends on MathemaSharp, never the opposite. The bridge `MathemaSharp.NDSharp` (NDArray to `T[]`, `T[,]`, `Complex<double>[]`, typed LU and least squares) moved to the NDSharp repository as `NDSharp.Mathema` (package `NDSharp.Mathema` 0.1.0-net11-preview.1, namespace `NDSharp.Mathema`, with its 16 tests), and `MathemaSharp.Benchmarks` no longer references NDSharp. The feed still holds `MathemaSharp.NDSharp` 0.2.1-net11-preview.1: it is obsolete.

## 2026-11-06 — wavelets in the kernels

`MathemaSharp.Kernels` gained `WaveletTransform` (`Dwt`, `Idwt`, `CoeffLength`: one level of the discrete wavelet transform of a line, nine extension modes) and `WaveletFilterBank` (106 PyWavelets filter banks, generated from PyWavelets 1.8.0). They come from `NDSharp.Wavelets` with the same arithmetic (195 929 results identical by SHA-256 before and after); `NDSharp.Wavelets` now applies them along an axis and keeps its public API. Kernel tests: 153. Known problem carried over: `Dwt` in mode `antireflect` on a signal of length 1 does not terminate (stack overflow) — see NDSharp OPENPOINTS N-16.

## 2026-11-06 — dense linear algebra in LinearAlgebra

`MathemaSharp.LinearAlgebra` gained `DenseLinearAlgebra` (LU with partial pivoting, LU solve, sign and log-determinant, symmetric eigendecomposition by Jacobi, thin SVD by one-sided Jacobi, orthonormal basis completion) and `GeneralEigen` (eigenvalues and eigenvectors of a general real or complex matrix), on flat row-major `double[]`. They come from NDSharp with the same arithmetic (738 `numpy.linalg` results identical by SHA-256 before and after); NDSharp, and through it `numpy.linalg` in PySharp, now run on them. New test project `MathemaSharp.LinearAlgebra.Tests` (12 tests). Open: generic versions, and MatSharp's own `det/inv/svd/eig` still run on `LuFactorization<T>` or its own code: to be compared with these (Octave oracle) and unified.

## 2026-11-06 — fluid mechanics: the Navier-Stokes numerics move into the engine

Everything reusable in the Navier-Stokes article is now in MathemaSharp, generic over `IFloatingPointIeee754<T>`, as high in the stack as it can go:

* `MathemaSharp.Core` — `Acoustics` (MIDI note number of a frequency and back).
* `MathemaSharp.Kernels` — `GridStencils` (central differences, five-point Laplacian, hybrid central/upwind advection, divergence, curl, RMS divergence on `T[j, i]` grids) and `Calculus` (cumulative trapezoid along the rows of a grid, linear interpolation, RMS against a reference, upward zero crossings and their mean period).
* `MathemaSharp.LinearAlgebra` — `GridPoisson` (successive over-relaxation for the five-point Poisson equation with a caller-supplied boundary action; residual RMS).
* `MathemaSharp.Fluids` (new) — `FluidMechanics` (Reynolds number, flow regime, Darcy friction factor with Haaland, pressure drop, drag force, shedding frequency, Beaufort number), `PipeFlow`, `CavityFlow<T>` (Chorin projection method, lid-driven cavity), `LatticeBoltzmannD2Q9<T>` (flow past a cylinder).

`NavierStokes.Core` keeps what is the article's own — the fluid and shape tables, the argument checks, the reports and the charts — and its `CavitySolver`, `CylinderLbm`, `Pipe`, `Wind`, `Flow` and `VortexShedding` are thin double-precision faces over those types. With `double` the 242 outputs of the solvers and formulas (cavity fields, stream function, centre line, energy history, LBM vorticity and probe, Strouhal, pipe, drag, Beaufort, musical note) have the same SHA-256 before and after, and the article's own `ns selftest` passes. New tests: Kernels 163, LinearAlgebra 21, Fluids 15.

## Geometry plan — first implementation slice
Vector2<T> and Vector3<T> are implemented in the BCL-only Geometry project and registered with their tests. Arithmetic, dot/cross, length, scaled normalization, distance, unsigned angle in radians, lerp, projection and value equality are available. Five tests cover double, float, Half, Decimal64 and a System.Numerics reference. Solution Debug build and tests passed. No pre-change test baseline was executed. Phase 1 remains incomplete: matrices and quaternions are pending; phases 2–5 are not started; phase 6 remains excluded. No consumer code moved and no fingerprints required yet.

## Geometry — Matrix3 implementation
Matrix3<T> adds row-major storage with column-vector transforms (A*B applies B first), identity, translation, rotation, scale, composition, transpose, determinant, inverse and point/direction transforms. Nonfinite or singular inverses and invalid homogeneous coordinates throw InvalidOperationException; directions require affine matrices. Inverse is not a conditioning guarantee. Geometry source version is preview.2.
Release geometry baseline 5/5; first new run 9 passed/1 failed (Half inverse rounding), corrected without changing tolerance; rerun 10/10. Release solution build: zero warnings/errors; solution tests: 867 passed, zero skipped/failed. Phase 1 still needs Matrix4 and Quaternion; phases 2–5 pending; phase 6 excluded. No consumer migration, publication, rendering or ecosystem gate. Extreme conditioning/scaled inverse paths need additional tests.

## Geometry — Matrix4 implementation
Matrix4<T> adds 3-D homogeneous transforms with row-major storage acting on column vectors: identity, translation, scale, rotations X/Y/Z and normalized axis-angle, multiplication, transpose, determinant, partially pivoted Gauss-Jordan inverse, and point/direction transforms. Zero pivots/nonfinite inverse results throw; no conditioning guarantee. Determinant and inverse currently allocate scratch arrays. Source preview.3, not packed. Release geometry baseline 10/10, after 15/15; solution build zero warnings/errors, solution tests 872 passed, zero failures/skips. No failed run in this slice. Quaternion remains to complete phase 1; phases 2–5 pending, phase 6 excluded. No rendering, consumer migration, ecosystem gate, performance or ill-conditioned/extreme-format corpus tested.

## Geometry phase 1 — primitives implemented
Quaternion<T> completes the planned primitive family with (x,y,z,w) storage, Hamilton product, conjugate, scaled normalization, axis-angle creation, rotation matrix conversion, vector rotation and shortest-path SLERP for t in [0,1]. Rotation matrix import rejects nonfinite, translated, reflected, scaled and nonorthogonal inputs (orthogonality tolerance 64 spacings at one). Matrix3/Matrix4 conventions are column vectors and right-hand composition first; quaternion equality is component equality, not rotational equivalence. Geometry is BCL-only, source preview.4, not packed.
Release geometry baseline 15/15, after 20/20; solution build zero warnings/errors, solution tests 877 passed, zero failures/skips. All four requested types are exercised; matrix conversion branches, antipodal/coincident SLERP, composition, length and conjugate properties, and float Numerics references pass. No failures in this slice. Phase 1 functionality is implemented; performance, ill-conditioning/extreme-input corpus and ecosystem rendering remain unverified. Phases 2–5 pending; phase 6 excluded. No existing algorithm moved, so no migration fingerprints yet.

## Geometry phase 2 — polygons and shapes
Polygons adds signed shoelace area, algebraic centroid, closed perimeter, orientation, winding-number LocatePoint (Outside/Boundary/Inside), BoundingBox2<T>, Andrew monotone-chain hull and iterative Douglas-Peucker open-polyline simplification. Finite coordinates required; boundary tests use exact T comparisons. Empty area/perimeter are zero; empty bounds and fewer-than-three centroid throw; zero-area centroid throws. Hull removes duplicates and collinear intermediate points and is CCW without a closing duplicate. Self-intersections use algebraic area and nonzero winding, not union geometry. Simplification preserves endpoints but is not polygon-topology preserving. Narrow-format overflow/ill-conditioned predicates remain unverified. Source preview.5, not packed.
Geometry Release baseline 20/20, after 25/25. Solution Release build zero warnings/errors. First solution run: 881 passed, 1 failed in unchanged Kernels WarmDoubleReductionsAllocateNoManagedBytes (8 bytes); isolated rerun 1/1; complete rerun 882 passed, no failures/skips, without code changes. Cause remains unknown, not fixed. Phase 2 implemented; phase 3 intersections/distances next, phases 4–5 migrations pending, phase 6 excluded. No consumer migration, performance checks, rendering or ecosystem gate.

## Geometry phase 3 — intersections and distances
Intersections provides closed segment/segment intersections (including point segments and collinear overlap), infinite line/circle and circle/circle intersections, point/segment distance, filled-polygon distance and closed circle/axis-aligned ellipse membership. Segment2<T> describes endpoints; Intersection2<T> discriminates None, Point, TwoPoints, Overlap and Coincident. Coordinates/radii must be finite; circle radius may be zero, ellipse axes must be positive, line direction nonzero. Boundaries included; predicates use exact T comparisons, not tolerance snapping. Empty polygon distance rejected. Coincident positive-radius circles have infinitely many intersections; coincident zero-radius circles are one point. Results ordering documented in API comments. Source preview.6, not packed.
Release Geometry baseline 25/25, after 29/29; solution Release build zero warnings/errors; solution 886 passed, no failures/skips. Four-format cases include tangency, internal/external circles, overlap, degenerate segments, filled-polygon distances and invalid input. No failures this phase. Optional LBM mask change was deliberately not performed; article selftest and its fingerprint were not run. Extreme conditioning/overflow, performance, rendering and ecosystem gate not tested. Phases 1–3 implemented; fingerprinted PlotSharp and NDSharp migrations (4–5) remain pending; phase 6 excluded. Previous intermittent kernel allocation failure remains unexplained, not fixed by this green run.

## Geometry phase 4 — contour migration
PlotSharp delegates its shared contour traversal to MathemaSharp.Geometry.IsoContours; Charts.MarchingSquares overloads and Segment/Segment<T> return types are unchanged. RectilinearContours<T> retains INumber<T> (including decimal); the engine exposes a legacy-compatible Trace plus the IFloatingPointIeee754 MarchingSquares API returning Segment2<T>. Fixed edge order, summed-corner policy, exact-level segments and arithmetic order preserved. Geometry source preview.7; PlotSharp preview.3; neither packed. Direction PlotSharp -> Geometry -> BCL, no cycle.
Fingerprint: 2922 cases, two pre-change runs and two post-change runs identical: 69B10DD0254A1AE95D1B0881D341E5A34EF6E2397ED6E994B6EDF22C0714FEB6. Harness in BuildArtifacts/tmp/geometry-contour-fingerprint.cs, logs in BuildArtifacts/logs/geometry-contours.log. Old algorithm removed only after fingerprint match and green tests.
Initial PlotSharp baseline could not compile NavierContourTests because the article had already removed Charts.MarchingSquares. Tests now call PlotSharp compatibility overload through a tuple adapter; frozen expected coordinates and assertions unchanged. This is a repaired test target, not an independent article oracle. Post-removal solution build and tests pass: PlotSharp 242 + CLI 10; MathemaSharp 891 (Geometry 34). Both builds zero warnings/errors. Public signatures preserved by source inspection; prebuilt NuGet consumer runtime loading, full NDSharp tests, article selftest, rendering/UI and ecosystem gate not executed. PlotSharp solution references currently build article/engine dependencies in Debug even under Release; article output still follows its preexisting local bin configuration. Phase 5 camera/projection pending; phase 6 excluded.

## Geometry phase 5 — camera and painter ordering
NDSharp.Plot delegates perspective projection, world/view/projection matrices, aspect normalization, projected-box fit, stable back-to-front sorting and average depth to Camera<T>/DepthOrdering in MathemaSharp.Geometry. Public Plot3D.Project stays unchanged. Artists, Skia paths/paints, frame panes, grid/ticks/text and viewport acquisition remain in NDSharp. Inspected Plot3D.cs and Artists.cs: no existing orthographic projection or 3-D clipping to migrate; the latter contains separate 2-D annotation clipping.
Fingerprint on 2304 projected points plus scatter/polygon order and ties, including inverted limits, viewport sizes and near-pole/pole views: 5B92443FDF5A7BBD506E3693B9C8F67E05CAE66D822B3A65ADDEBF48324ABF7C. Two baseline runs, post-route run and post-removal engine-order run identical. Original and engine-order harnesses in BuildArtifacts/tmp. Legacy arithmetic retained (including IEEE results for singular views/ranges); no new validation or clipping semantics. Generic constants round from the predecessor's double literals.
Geometry 39/39 across four formats; MathemaSharp solution 896 passed, zero warnings/errors in build. NDSharp solution 862 passed (core 700, Plot 46), no skipped/failed; build 15 nullable warnings in unchanged Image/Frame files. All runs logged through Log-TestRun.ps1; details in BuildArtifacts/logs/geometry-contours.log. Full pre-change NDSharp suite was not run; migration baseline is the repeated fingerprint. Geometry preview.8, NDSharp.Plot preview.3; no packages/push/install. Source phases 1–5 are implemented in inspected scope; phase 6 excluded. Full ecosystem gate, prebuilt consumers, independent matplotlib accuracy, performance and broad conditioning remain unverified.

## 2026-12-12 — machine learning: plan and first slice

The plan is in [LEARNING-PLAN.md](LEARNING-PLAN.md). It narrows the exclusion written above under "Out of scope": transformers and diffusion models are in scope at teaching size, foundation models and GPU/BLAS are not.

- [x] New library `MathemaSharp.Learning` 0.1.0-net11-preview.1 (on `MathemaSharp.Kernels` and `MathemaSharp.LinearAlgebra`): `RegressionTree`, `GradientBoosting`, `MatrixFactorization` (ALS and SGD). Source only, not packed.
- [ ] Next: the gate and the package, which close phase 1; then backpropagation in `MathemaSharp.Neural`.

## 2026-12-12 — machine learning: the plan is implemented

All the phases of [LEARNING-PLAN.md](LEARNING-PLAN.md) are done at teaching size.

- [x] `MathemaSharp.Learning` 0.1.0-net11-preview.2: trees and boosting, matrix factorisation, BPE, value iteration and Q-learning, exact and HNSW search.
- [x] `MathemaSharp.Neural` 0.1.0-net11-preview.1: tensors with reverse-mode differentiation, layers, SGD and Adam, tiny GPT, diffusion, REINFORCE.
- [x] `MathemaSharp.Kernels` 0.1.0-net11-preview.3: vectorised and parallel `MatMul`.
- [ ] Possible next steps, none decided: benchmarks of training, a faster convolution, optimiser state in saved models, PySharp or MatSharp bindings, the notebooks in the ecosystem gate.


## 2026-12-16 — saving and loading models

- [x] Done for every model of `Learning` and `Neural` (0.2.0-net11-preview.2).

## Electronics course: what it needs here (2026-12-20, planned)

Plan and order: [Courses/Electronics/PLAN.md](../Courses/Electronics/PLAN.md). Each item is due just before the chapter in brackets (part.chapter).

- [x] Complex LU, solve, determinant, QR, least squares and singular values, generic over `Complex<T>` (`ComplexLinearAlgebra`, 0.3.0-net11-preview.3) [3.1]: 2026-12-20.
- [ ] Generalized eigenvalues [4.10].
- [ ] ODE solvers with step control [2.6]; quadrature [3.5]; scalar root finding [5.2].
- [x] Circuits (`MathemaSharp.Circuits` 0.1.0-net11-preview.1, 2026-12-20): netlist, modified nodal analysis, DC [1.8], transient of linear circuits [2.7].
- [x] Circuits: AC [3.4] (0.1.0-net11-preview.2).
- [x] Circuits: nonlinear with Newton [5.3], BJT, JFET and MOSFET models [6.9] (0.1.0-net11-preview.3, 2026-12-20).
- [ ] Circuits: junction capacitances, temperature dependence of the saturation current.
- [ ] Control (new library, name to confirm): transfer functions [4.3], partial fractions and time responses [4.5], frequency response [4.6], margins [9.5], filter prototypes [11.2], root locus [13.4], state space [13.9], discretisation [13.11], discrete frequency response [13.12].
- [ ] Power electronics: ideal switches with events in Circuits [15.7], PWM [15.12], Clarke and Park transforms [15.15].
- [ ] Photovoltaics (library, name to confirm): solar position, single-diode cell and module [16.1-16.3].
- [ ] Audio and spectrum: WAV files [14.1], window functions [14.3], short-time transform [14.4], FIR design and second-order sections [14.7].
