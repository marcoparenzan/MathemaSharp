<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="branding/logo-dark.svg">
    <img alt="MàthemaSharp" src="branding/logo.svg" height="72">
  </picture>
</p>

# MàthemaSharp

> **Part of [ScienceSharp](../ScienceSharp)** — the Science suite. Targets **.NET 11**. Status: preview, not published. License: MIT.
> **Form:** NuGet libraries (`MathemaSharp.Core`, `.LinearAlgebra`, `.TimeSeries`, `.Quantum`, `.NDSharp`). New: `MathemaSharp.Learning` (trees, gradient boosting, collaborative filtering, BPE, reinforcement learning, vector search) and `MathemaSharp.Neural` (backpropagation, convolution, a tiny GPT, diffusion); see [LEARNING-PLAN.md](LEARNING-PLAN.md). Global tool `mathema` (stats, acf, diff, forecast on a CSV column). Also hosts the ecosystem gate (`ops/ValidateEcosystem.cs`).

| [README](README.md) | [USAGE](USAGE.md) (install first) | [ARCHITECTURE](ARCHITECTURE.md) | [ROADMAP](ROADMAP.md) | [OPENPOINTS](OPENPOINTS.md) |
| --- | --- | --- | --- | --- |

A family of mathematics libraries based on Generic Math. The brand is written **MàthemaSharp**, with a grave accent on the first a; packages, assemblies and namespaces use **MathemaSharp** without the accent.

## Arrays: one typed array under the dynamic one (2026-12-12, branch, not merged)

`MathemaSharp.Arrays`: `NDArray<T>`, an n-dimensional array generic over the Generic Math interfaces, with views (including reversed ones),
broadcasting, elementwise operations, reductions and matrix products. `MathemaSharp.Neural` is built on it: `Variable<T>` (formerly `Tensor<T>`).
Matrices in the public APIs of the libraries are `NDArray<T>`, not `T[,]`. See [ARRAYS-PLAN.md](ARRAYS-PLAN.md) and [USAGE.md](USAGE.md).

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

`GenericMath.Sinh<T>`, `Cosh<T>` and `Tanh<T>` now forward to the BCL without
conversion, using `IHyperbolicFunctions<T>`. Six IEEE formats pass special-value
and byte-parity tests. Core: 234 baseline → 240 passed; solution after: 547 passed.
Source version: preview.20, not packaged. Span/complex shapes, independent accuracy
and the post-change full ecosystem gate remain pending. No builtin migration.
Evidence: `D:\Dev\BuildArtifacts\handoff\core-step1-hyperbolic-resume`.

## Consolidated common-core review delivery — 2026-11-01

Consolidation gate passed **33/33** (`20261101-133722`, no images): solution 541 tests,
Core 234, and 624 C#/F# comparison rows. PySharp has 1546 passed / 13 skipped; its
previously pending cancellation patch was reviewed against CPython 3.12.10 and
committed as 9765f45 under explicit user authorization. Original patches are retained.
Exact final source heads and the committed-source acceptance rerun are recorded in
`D:\Dev\BuildArtifacts\handoff\20261101-133221-authorized-final-consolidation`.
This is current-machine source verification, not a fresh-machine package release.
The full common-core roadmap is not complete. Review implementation, remaining work
and decisions in [the delivery status](../ScienceSharp/docs/language-common-core/README.md).
Earlier blocked-gate sections below retain historical evidence.

## C#/F# source corpus

A net11 F# runner andxUnitintegration test compare624 rows across sixIEEE formats:
mathematicalconstants,six scalarfunctions andphysicalvalue/uncertainty orrepresentability
errors. Both call commoncore;this is same-runtime language interoperability,not an
independentaccuracy oracle orcross-platform guarantee. Solution541/541,Core234/234.

## Recomputed physical derived constants (source branch)

MolarGas/Faraday/ReducedPlanck added fromexactSI inputs. R/F use exactdecimal
products;hbar uses100stable digits withmpmath160/200 agreement,not printedNISTellipsis.
Formula/GeneratedPrecisionDigits metadata exposed. Catalog13(7SI/3measured/3derived),
Core234/234,no package orfull catalog yet.

## First measured physical constants (source branch)

G,fine-structure alpha andvacuum permeability mu0 added withNIST measurement
uncertainty;catalog10 definitions (7exactSI/3measured),Core226/226. mu0 is Measured,
not an exact4pi definition. Get rejects uncertainty underflow instead of returning
falsezero measurement error. No full measured/derived catalog orpackage.

## Seven SI defining constants (source branch)

PhysicalConstants.Get<T>(exactNistName) exposes rounded typed values and immutable
ExactSi source metadata for seven definitions,generated from pinned raw/source data.
Double facades included. Nonfinite overflow/zero underflow throw;ExactSi is not
an exact-representation promise for T. Core219/219,no measured/derived values or package.

## Coherent SI dimension parsing

SiDimensions and SiUnitDimensions model seven base exponents and parse coherent
SI products with integer powers. CODATA coverage293 supported/62 unsupported rows;
unknown units are not inferred dimensionless. No scale conversion/prefixes/non-SI
or parenthesis/slash support. Core210/210,no package or typed physical catalog yet.

## Checksummed CODATA source import

NIST CODATA2022 imported as355 source records,81 exact markers and62 printed
truncated values. Parser retains text/units and flags; no typed physical catalog or
SI dimension inference yet. Pinned SHA256 protects source changes. Core183/183.
Generated data under ops/data; raw snapshot external. No package/builtin change.

## Mathematical definition catalog (source branch)

MathematicalConstants.Definitions/Get expose13 immutable definitions: symbol,
Mathematical status,dimensionless SI vector,generated decimal value,source/precision
and zero measurement uncertainty. Value<T>() parses invariantly,matching typed fields.
Core173/173;no physical/CODATA entries or package. Zero uncertainty is not decimal approximation error.

## Mathematical family values covered (source branch)

EulerGamma/GoldenRatio/Catalan/Apery complete the13 mathematical values listed in
COMMON-CORE3.3. Seventy-eight six-format rounding references pass (Core164/164).
All values generated at100 digits; full metadata catalog and physical constants
remain unimplemented, and no new package was produced.

## Base-logarithm constants (source branch)

Sqrt3/Log2E/Log10E added: nine generated100-digit values and54 format references.
Log2E/Log10E are computed at high precision before rounding, not from rounded Ln2/
Ln10. Core164/164 (existing format tests expanded), no package or builtin change.

## Additional mathematical constants (source branch)

MathConstants<T> now also exposes Sqrt2/Ln2/Ln10. Six generated100-digit values,
36 rounded format references, Core164/164. Decimal quantization follows magnitude
exponent; prior Pi/Tau/E references remain protected. No new package or builtin.

## Generated mathematical constants (source branch)

MathConstants<T>.Pi/Tau/E parse generated100-digit values once per floating type.
Mpmath1.3.0 calculations agree at160/200 digits; six IEEE rounded references pass
(Core164/164). Tau is generated independently, not twice rounded Pi. No physical
catalog or other mathematical constants yet; no new package.

## Integral rounding spans (source branch)

Floor/Ceiling/Truncate now have scalar-equivalent span overloads with exact in-place
and pre-write overlap/length validation. Seven formats plus warmed-double allocation
check pass (Core158/158). No new package or interpreter builtin.

## Explicit rounding spans (source branch)

Round span overloads require RoundingMode, optionally digits, with exact in-place
and pre-write destination/policy validation. Seven formats pass scalar-bit parity
for every mode; Core150/150. Digits delegate to T: huge positive digits can return
unchanged values on IEEE types, while decimal rejects them. No package/builtin.

## Elementary spans (source branch)

Sqrt/Exp/Log now share the span contract: scalar-equivalent bits, exact in-place,
pre-write bounds/overlap validation and untouched output tail. Six IEEE format tests
and warmed-double zero-allocation check pass; Core143/143. No new package/builtin.

## Trigonometric spans (source branch)

Sin/Cos/Tan now accept ReadOnlySpan input and Span destination, using the same
scalar operations. Exact in-place allowed; partial overlap/short destinations
rejected before writing. Six IEEE formats pass bit parity; warmed double calls
allocate zero managed bytes in the test. Core136/136, no new package or builtin.

## Independent double reference corpus

Forty finite Sqrt/Exp/Log samples are generated from exact binary64 inputs using
Python standard-library decimal at 100/200 digits, requiring stable reference bits.
Maximum measured error is 0 ULP on the recorded Windows runtime; acceptance tests
allow at most 1 ULP for this sample corpus. Core suite 129/129. This is not a universal
accuracy bound; mpmath, trig and other-format external references remain pending.

## Common-core elementary forwards (source branch)

GenericMath now also exposes Sqrt, Exp and Log with the weakest root/exponential/
logarithmic interface constraints. Six IEEE types pass domain, special-value and
same-BCL byte-parity tests; Core suite is 126/126. No external accuracy claim or
language builtin migration. New source API is not packaged.

## Common-core trigonometric forwards (source branch)

`GenericMath.Sin`, `Cos` and `Tan` now forward to T's BCL implementation using
`ITrigonometricFunctions<T>`. Six IEEE formats pass byte-parity and special-value
checks (Core 120/120). This verifies forwarding, not external mathematical accuracy
or cross-platform reproducibility. No Python/MATLAB builtin changed.

## Common-core scalar rounding (source branch)

The scalar surface also provides `Floor<T>`, `Ceiling<T>` and `Truncate<T>` as
`IFloatingPoint<T>` BCL forwards. All seven formats pass finite and IEEE special-value
checks; Core tests are now 114/114. No interpreter builtin has been switched.

`MathemaSharp.GenericMath.Round<T>` forwards to BCL generic rounding with explicit
`RoundingMode`: ties-to-even, ties-away, toward zero, negative or positive infinity.
Both integer and decimal-digit overloads use `IFloatingPoint<T>`. Digit ranges are
those of T; negative-digit rounding is not added. Seven-format tests pass; no
language builtin migrated, new package produced or cross-platform claim made.

## Documentation and history

- [CHANGELOG.md](CHANGELOG.md): reconstructed log of the changes, checks, packages and limits.
- [ROADMAP.md](ROADMAP.md): current state and activities still to be completed.
- [NET11-MIGRATION.md](NET11-MIGRATION.md): detail of the migration and of the ecosystem checks.
- [ARCHITECTURE.md](ARCHITECTURE.md): structure, decisions and API inventory.

For the up-to-date state the first section of the roadmap prevails; the historical counts reported further on describe earlier checks.

## Full verification

```sh
dotnet msbuild ops/validate.proj -t:Baseline
```

On Windows: Release build, 22 selected notebooks and tests, with reports/logs in `ops/artifacts/baseline/`. Last verification: **272 tests passed, 3 suspended**. Explicit exclusions: NDSharp, PySharp and scenario notebooks. Details in [USAGE.md](USAGE.md#full-baseline--one-command).

## Libraries

| Library | Contents | Usage | Reference |
|---|---|---|---|
| MathemaSharp.Core | Generic Math, precision, SIMD and DFT | [Usage](USAGE.md#mathemasharpcore--usage) | [Reference](ARCHITECTURE.md#mathemasharpcore--reference) |
| MathemaSharp.LinearAlgebra | Matrices, QR, LU, norms and linear systems | [Usage](USAGE.md#mathemasharplinearalgebra--usage) | [Reference](ARCHITECTURE.md#mathemasharplinearalgebra--reference) |
| MathemaSharp.Quantum | Generic complex states and operators | [Usage](USAGE.md#mathemasharpquantum--usage) | [Reference](ARCHITECTURE.md#mathemasharpquantum--reference) |
| MathemaSharp.TimeSeries | Statistics and time-series forecasting | [Usage](USAGE.md#mathemasharptimeseries--usage) | [Reference](ARCHITECTURE.md#mathemasharptimeseries--reference) |
| NDSharp.Mathema | ndarray bridge, not yet fully generic | [Usage](USAGE.md#mathemasharpndsharp--usage) | [Reference](ARCHITECTURE.md#mathemasharpndsharp--reference) |

## Structure

```text
src/MathemaSharp.slnx
src/libs/MathemaSharp.<lib>/
notebooks/Core/
notebooks/LinearAlgebra/
notebooks/Quantum/
notebooks/TimeSeries/Scenarios/
notebooks/NDSharp/
notebooks/shared/
refs/branding/
```

Usage and Reference are organised by library in the root documents, without duplicating the catalogue. The `src/imports/NDSharp` snapshot remains unchanged and outside the solution.

## Getting started

```sh
dotnet build src/MathemaSharp.slnx -c Release
dotnet test src/MathemaSharp.slnx
pwsh scripts/run-notebooks.ps1
dotnet run --project src/apps/MathemaSharp.Docs/MathemaSharp.Docs/MathemaSharp.Docs.csproj
```

The environment requires the .NET 11 SDK indicated by `global.json` and the feeds in `nuget.config`. The kernels already on .NET 11 support the new Decimal32/64/128 according to their respective constraints. A few projects remain net10.0: this reorganisation does not change their target. Not all the imported kernels are converted to Generic Math.

The renaming is a **breaking change**: update `using Numbers.*`, project references and assembly names to `MathemaSharp.*`. The notebooks were moved and the previous outputs cleared: they must be rerun. The documentation site has not been verified in the browser.

## License

MIT, Copyright (c) 2026 Marco Parenzan; see [LICENSE](LICENSE). This code was developed with the assistance of generative AI tools. Third-party material, where present, keeps its own license; see THIRD-PARTY-NOTICES.md in `NDSharp/src/NDSharp.Plot` for the matplotlib-derived parts.

## A note on licensing

This is a development exercise, not a commercial effort and not a way to take anything from anyone. It tries to show that .NET and C# can do the same kind of
scientific work as Python, in the hope that someone will try it. Its licensing, including the third-party material it adapts or credits, was reviewed with the help
of generative AI, with the aim of the greatest respect for the rights of the owners. That is not legal advice, and some points are still open: they are listed in
[LICENSING.md](../ScienceSharp/LICENSING.md). If you own material that is used here and have a concern, please open an issue: it will be discussed and, if needed, fixed or removed.

### Geometry (source preview)
`src/libs/MathemaSharp.Geometry` provides generic 2-D and 3-D vectors. This is the first slice of GEOMETRY-PLAN.md, not the complete library.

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
