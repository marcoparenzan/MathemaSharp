# Arrays work — log

Diary of the work planned in [ARRAYS-PLAN.md](ARRAYS-PLAN.md): what was done, decided and found, in order. Test runs are also recorded in `D:\Dev\BuildArtifacts\logs\test-runs.log`.

## 2026-12-12

### Decisions by the owner

- Correctness and cleanliness first; dependencies, earlier decisions and public APIs may change; nothing is released until everything holds together.
- Coherence and long-term efficiency decide; Generic Math everywhere.
- Boundaries where a fixed type may stay are approved: language values, external libraries and .NET date types, `TimeSeries/Interop.cs`, drawing coordinates. `Articoli` is out of scope.
- Start phase 0.

### Starting point

| Repository | Commit on `main` | Ahead of origin | Uncommitted |
|---|---|---|---|
| MathemaSharp | `85c6ed6` | 9 | `ARRAYS-PLAN.md`, this file |
| NDSharp | `4dfe9a2` | 0 | none |
| PySharp | `495a25a` | 1 | none |
| MatSharp | `fa0bc4e` | 0 | none |

### Phase 0

- Before today's approval: probe of `System.Numerics.Tensors` (`D:\Dev\BuildArtifacts\tmp\arrays-spike`), results in the plan.
- Started the baseline ecosystem gate; console in `D:\Dev\BuildArtifacts\MathemaSharp\arrays-baseline\gate-console.log`.

### Inventory: what was read today

| Area | Found | Destination |
|---|---|---|
| NDSharp `Indexing.cs` | two `switch` on `DType` for gather and scatter; index resolution is type-free | gather, scatter and slicing to Arrays |
| NDSharp `np.Shape.cs` | views and copies, no element arithmetic | Arrays |
| NDSharp `np.Creation.cs` | `Arange`, `Linspace` computed in `double`, then cast (NumPy semantics) | generic in Arrays; NDSharp keeps choosing `T = double` |
| NDSharp `Cast.cs` | conversions branch on `typeof(T)`; reproduces NumPy float-to-integer behaviour | stays in NDSharp: it is a NumPy rule |
| `switch` on `DType` | 341 lines match, most in `KernelPath` (114), `Elementwise` (77), `Cast` (41), `DType` (40), `Indexing` (26) | one dispatch helper |
| `NDSharp.Image` | loops only move data; computation is OpenCV's | boundary confirmed (`Cv.Dnn` output decoding to check) |
| `NDSharp.Frame` | 279 loops; statistics in `double` | to generic kernels |
| `NDSharp.Plot`, `PlotSharp` | own tick and level computation in `double` | generic data step, then drawing |
| `PySharpLib.Numpy` | 301 calls into shared code | thin binding, as expected |
| `PySharpLib.Pandas` | 263 loops, 12 shared calls | to check what duplicates `NDSharp.Frame` |
| `TimeSeries`, `Fluids` | `T[,]` in the public API of Kalman, VAR, cavity flow, lattice Boltzmann | phase 4 |
| FFT | two implementations: `Core/Signals.Fft` (generic, `Complex<T>`, rejects non-finite values) and `Kernels.Fourier` (`double` only, exact quadrant twiddles) | one generic FFT in Kernels with exact twiddles; Core keeps its checks |
| `Core`, `Geometry`, `Fluids` doubles | magnitude guards and published tables | small fixes; tables are constants |
| MatSharp | **two storage models**: `Mat` keeps every class, `int64` included, in `double[]`; `GenericScalar<T>` is typed and 2-D | `Mat` onto the typed array: the largest item of phase 6 |

### Finding: complex arithmetic differs from NumPy

20 000 random pairs, bit-for-bit comparison with NumPy 2.5.3 on this machine (programs in `D:\Dev\BuildArtifacts\tmp\arrays-complex64`).

| Implementation | multiply differs | divide differs |
|---|---|---|
| NDSharp `complex128` today (`System.Numerics.Complex`) | 8725 | 8582 |
| NDSharp `complex64` today (`double`, then rounded) | 8084 | 14547 |
| `Complex<float>` of .NET | 8677 | 8589 |
| **fused multiply-add for the product, Smith's algorithm for the quotient** | **0** | **0** |

The differences are in the last bits, but they are real. The zero-difference form is expressible in Generic Math (`T.FusedMultiplyAdd`), one implementation for both precisions. Fused multiply-add on the machine of NumPy is assumed: not checked on other processors. Complex matrix product and reductions were not compared.

### Finding: MatSharp loses integers above 2^53

`Mat` keeps `int64` and `uint64` in `double[]`. Same script in Octave 11.3.0 and MatSharp (`D:\Dev\BuildArtifacts\tmp\arrays-matsharp\bigint.m`):

| Expression | Octave | MatSharp |
|---|---|---|
| `int64(9007199254740992) + int64(1) - int64(9007199254740992)` | 1 | **0** |
| `intmax('int64') - 1` | 9223372036854775806 | **9223372036854780000** |

### Finding: gaps in NDSharp complex support

`np.Var`, `np.Max` and `np.CumSum` on `complex64` and `complex128` raise `NDNotSupportedException`; NumPy supports them.

### Baseline

| What | Result |
|---|---|
| Ecosystem gate (`--no-images`) | 0 failed steps, report `20261212-173525`. Rewrote 8 notebooks with version strings only; restored |
| MathemaSharp tests | LinearAlgebra 21, Kernels 167, Learning 44, Core 380, Docs 7, Quantum 58, TimeSeries 146, Neural 41, Fluids 15, Geometry 39, Cli 13 |
| NDSharp tests | core 700, Plot 46, Frame 62, Image 6, Mathema 19, Cli 9, kernel 5, Notebooks 15 |
| PlotSharp, JupyterSharp tests | 242 + Cli 10; 74 |
| PySharp tests | 1718 passed, 13 skipped |
| MatSharp tests (full, outside the gate) | 331 + kernel 6 |
| Fingerprints | 126 (6 are the complex gaps above), identical between two runs: [ops/arrays-baseline/fingerprints.txt](ops/arrays-baseline/fingerprints.txt) |
| Timings | [ops/arrays-baseline/timings.txt](ops/arrays-baseline/timings.txt), program [ops/ArraysBaseline.cs](ops/ArraysBaseline.cs) |

### `TensorPrimitives` against a plain loop (1 000 000 `double`, one run)

| Operation | Speed | Same bits |
|---|---|---|
| add | about 2.3 times faster | not compared |
| sum | about 4 times faster | no: the order differs (measured before on `float`) |
| exp | **slower** (1.45 times) | **no**: 396 123 values of 1 000 000 differ from `Math.Exp` |

So: use it for add, subtract and multiply after checking the bits; not for transcendental functions or for sums.

### Last inventory items

- `Cv.Dnn` decodes the output of the YuNet model in `float`: the precision of the model, a boundary.
- `PySharpLib.Pandas` is mostly conversion of language values and dates. `PdEval.cs` has its own table of elementwise functions on `double`: a duplicate, phase 6.
- The `Tensor<T>` of Neural and of `System.Numerics.Tensors` clash by name as soon as both namespaces are imported (met while writing the baseline program).

### Left open

- MatSharp builtins beyond `LinAlg.cs` were not read one by one: they work on `double[]` and follow `Mat` in phase 6.
- Nothing is committed.


## Phase 1 (2026-12-12)

**Baseline with BenchmarkDotNet** (unchanged code): [ops/arrays-baseline/benchmarks.md](ops/arrays-baseline/benchmarks.md), cases in
`src/benchmarks/MathemaSharp.Benchmarks/ArraysBenchmarks.cs`. These are the numbers for the 10% rule.

**Finding.** BenchmarkDotNet 0.15.8 does not know the .NET 11 runtime for out-of-process runs: it prints "GetRuntimeVersion not
implemented", measures nothing and still exits 0. The existing benchmarks of the project are affected too (not fixed here). The new
cases use `[InProcess]`.

**Written.** `MathemaSharp.Arrays` 0.1.0-net11-preview.1: `NDArray<T>`, selectors and views, broadcasting, elementwise operations and
functions, reductions and running totals, matrix product, concatenate and stack. `MathemaSharp.Kernels` to preview.4.

**Kernels made generic** (their row of the Generic Math table): Fourier transform, twiddles, frequencies, complex sort, argsort and binary
search on `Complex<T>`; quantile positions in their own type; `Sum` and `Product` on `INumberBase<T>`; a floor division in the wavelets that
went through `double`. The members on `System.Numerics.Complex` and the quantile overload with `double` probabilities forward and compute
nothing. Proof that nothing moved: 24 064 lines of FFT, quantile and complex-order results, bit for bit identical before and after
(program in `D:\Dev\BuildArtifacts\tmp\arrays-kernels`), and the 126 fingerprints of phase 0.

**Decision.** The operators of `NDArray<T>` are those of the element type. NumPy's complex product and quotient are the operators
`FusedComplexMultiplyOperator` and `FusedComplexDivideOperator`, which NDSharp will ask for. Frozen NumPy values (1200 pairs, with
infinities, NaN, signed zeros and overflow) match bit for bit in both precisions.

**Performance.** [ops/arrays-baseline/phase1-typed.md](ops/arrays-baseline/phase1-typed.md).

**Tests.** MathemaSharp solution 1037 passed, 0 failed (new: Arrays 33, Kernels +6); NDSharp all passed; MatSharp 337 passed; PySharp
kernel 8 passed, PySharp 1717 passed, **1 failed**, 13 skipped. The failure,
`OpenIoErrorTests.A_retry_loop_succeeds_once_the_other_handle_lets_go`, passed three times out of three alone: it waits for a file that a
pool thread releases after 300 ms, probably late under the load of the whole suite. Not related to the kernels; the test is fragile.
The ecosystem gate has not been rerun in this phase.

**Left open.**
- Zero-copy conversion to the `Tensor<T>` of .NET: not written. It adds a package dependency and nothing consumes it yet.
- `ArrayView<T>` and the old `NDArray<T>` of NDSharp still exist (phase 2).

## Phase 2 (2026-12-13)

**Done.** `ArrayView<T>` and `NDSharp.NDArray<T>` are gone. `NDArray.AsTyped<T>()` and `NDArray.FromTyped` give the two faces over one buffer.
Bridges updated in `NDSharp.Mathema`, PySharp (`NumpyArrayViews`) and MatSharp (`MatArrayViews`). The tests of the removed types keep their
expected values on the new one. NDSharp is 2.8.1-net11-preview.4.

**Found by the gate.** `notebooks/NDSharp/01-generic-math.ipynb` used the removed type; the first search for users had not covered the
notebooks of MathemaSharp. Rewritten and run again in JupyterSharp; `notebooks/shared/NDSharp.csx` loads the new assembly.

**Removed scripts.** `ops/AddTypedNDArray.cs`, `AddTypedProducts.cs`, `ExtendTypedNDArray.cs` (one-off generators of the removed type) and
`ops/ReleaseGenericPackages.cs` (a one-off release that would set NDSharp back to 2.8.0). Nothing called them; they are in the git history.

**Still on the old API, on purpose.** `ops/VerifyNet11Packages.cs` consumes the packages of the local feed, which still have it: phase 7.

**Fragile test fixed.** The PySharp retry test failed twice when both test projects ran together; the file is now released by a dedicated
thread. Three solution runs, all passed.

**Tests.** NDSharp 862, PySharp 1726 (14 skipped), MatSharp 337, all passed; 126 fingerprints identical. Ecosystem gate, second run: 36 of 37
steps; `navier-web-ui` failed to see its web server start, had passed in the first run and passes alone. No full run with 37 of 37 yet.

## Phase 3 (2026-12-13)

**Done.** `MathemaSharp.Neural` is on `MathemaSharp.Arrays` (0.2.0-net11-preview.1). `Tensor<T>` is `Variable<T>`, which holds an `NDArray<T>`.
Broadcasting is complete, with `NDArray.SumTo` to take gradients back; the batch dimensions of `MatMul` broadcast. Data and hyperparameters are
generic. `CartPole<T>`, `IEnvironment<T>`, `DiffusionOptions<T>`, `PolicyGradientOptions<T>`; optimiser settings are properties.

**Checks.** The 26 PyTorch cases are unchanged and 4 new ones cover the new broadcasting (add, subtract, multiply, batched matmul); finite
differences in addition. The expected values of the existing tests did not change.

**Allocations.** The first port doubled the speed of a training step but allocated 160 kB instead of 107: the gradient of a matrix product made
a transposed copy and a temporary result. `Kernels.Products.AddMatMulTransposedRight` and `...Left` add into the gradient, in the same order of
sums. BenchmarkDotNet, `TrainStep`: 107.5 µs, 113 kB (before the phase: 286 µs, 107 kB): 5 % more memory, inside the threshold.

**Results that moved.** Starting values and noise are now computed in `T`, so `float` runs differ from before in the last bits; the two Neural
fingerprints of phase 0 changed for that reason, the other 124 did not. Notebooks 03–07 run again: 03, 04 and 05 print what they printed;
06 has one seed at 499.52 steps instead of 500; 07 goes from 47 % to 48 % at 3 000 steps.

**Found on the way.** Notebook 07 claimed 81 % after 8 000 steps. The code of before this phase, built apart and run, gives 71 %, as the new one
does: the figure was wrong already, and is corrected.

**Tests.** MathemaSharp solution 1054 passed, 0 failed.

## Phase 4 (2026-12-13)

**Done.** No public signature of the libraries takes or returns a `T[,]`; they use `NDArray<T>`. `LinearAlgebra` 0.3.0, `TimeSeries` 0.3.0,
`Quantum` 0.3.0, `Learning` 0.2.0, `Fluids` 0.2.0, `Geometry` 0.2.0, `Kernels` 0.2.0 (all `-net11-preview.1`). `MatrixAlgebra.Multiply`,
`Transpose` and `Identity` are gone: `NDArray<T>.MatMul`, `Transpose` and `Combine.Identity<T>(n)` replace them. `GridStencils` and
`Calculus.CumulativeTrapezoidAlongRows` take a span and the width of a row. Consumers updated: `NDSharp.Mathema`, MatSharp (column-major data
is passed as a view, without a copy), PlotSharp contours, and the Navier-Stokes article.

**Generic Math.** Reinforcement learning, general eigenvalues and the options of gradient boosting are generic. `BoostingOptions.InitialScore`
is `NaN` by default, meaning the best constant.

**Results.** 241 groups of results recorded before the change are bit-identical after it. The text outputs of the notebooks are identical too;
what differs is the runtime version, timings, and the signatures printed by the API catalogues.

**Fluids benchmarks** (BenchmarkDotNet, in process). Cavity step: 1610 µs before, 1482 after, 56 B per step in both. Vorticity: 347 µs, then
310. Lattice step, whose code did not change: 418 to 527 µs before and 449 to 598 after in alternated runs, so no difference can be read on
this machine.

**PySharp.** A typed array could not be indexed from Python: its indexer takes a span and returns a reference, and reflection can call neither.
The CLR bridge now reads and writes single elements, with negative positions, and reads `Shape` and `Strides`; one test. Methods that take a
`params` span (`Transpose()`, `Reshape`) are still not callable from Python: phase 6.

**Notebooks.** 32 run. Those that used the old signatures are ported; `notebooks/shared/*.csx` now reference `MathemaSharp.Arrays`.

**Tests.** MathemaSharp 1054, NDSharp 862, MatSharp 337, PlotSharp 252, PySharp 1719 (13 skipped), PySharp kernel 8 (1 skipped), all passed.
`ThreadingLocalTests` failed once in a full PySharp run and passed in three runs alone and in the next full run: it is unstable.
The `selftest` of the article passed.

**Debug copies in Release builds.** The first gate run of the phase failed on `NDSharp/01-generic-math`: "could not load MathemaSharp.Arrays".
A solution built in Release compiled in Debug every referenced project it does not list, and those copies ended up in the Release folders, also in
MathemaSharp's own. Two builds of one library do not have the same identity, so a notebook that reached both failed. Older than the arrays work,
but harmless until the libraries depended on each other this much. `ShouldUnsetParentConfigurationAndPlatform` is now `false` in the build
properties of MathemaSharp, NDSharp, MatSharp, PySharp and PlotSharp; after building all solutions there is one copy of each library.

## Phase 5: NDSharp delegates (2026-12-13)

NDSharp has no loop left over the elements of an array that `MathemaSharp.Arrays` has. What it keeps is dynamic and NumPy's: dtype
promotion and weak scalars, the choice of the element type (`Dispatch`), error messages, `complex64` storage, casts, printing and the
`np.*` surface. Done one family at a time: shapes and views, elementwise and casts, reductions with order statistics, scans and sorting,
matrix products and indexing. `RowWalker`, the per-dtype `switch`es and the lane preparation of `KernelPath` are gone.

**Added to `Arrays`.** `Elementwise.Select`; `Round`; `FusedComplex.Reciprocal`; `Rearrange` (take along, roll, tile, repeat, pad); in
`ArrayReductions` NaN policies, `Any`, `All`, `CountNonZero`, `ArgMax`, `ArgMin` and flattened running totals; `ArrayStatistics`,
`ArraySorting`, `Picking`. `ArrayReductions` now adds as NumPy adds for every layout: pairwise for adjacent elements, one after the
other otherwise. Before, a non-contiguous view was copied and then summed pairwise.

**Recorded behaviour.** `ops/ArraysDynamicBaseline.cs` records 34 907 NDSharp cases (dtype, shape, view or copy, strides, value hash,
exception and message). Against the start of the phase, the differences are:

- `reshape` and `ravel` return a view where the strides allow it, as NumPy does (checked with `shares_memory`); `flip` of an empty array
  keeps its offset;
- complex product, quotient, square and reciprocal have NumPy's last digits;
- `np.where` on dates and durations no longer throws `InvalidCastException`.

**`linalg`** (not in that file; recorded separately). `float32` and `float16` input was computed in `double` and narrowed; it is computed in
`float`. `float64` and integer results are bit-identical. `matrix_rank`, `lstsq` and `pinv` used the epsilon of `double`: a rank-deficient
`float32` matrix got full rank; it now agrees with NumPy on 300 random matrices. `pinv` returns `float32` for `float32`. `eig` of
single-precision input is computed in `Complex<float>` (500 matrices, worst relative residual 2.5e-7).

**Defect found in `LinearAlgebra`.** `CompleteBasis` scaled its tolerance by the ratio of the epsilons, which in `float` is 5.4: every
candidate was rejected, so the full `U` or `Vt` of a single-precision SVD was not orthogonal. It now uses the square root of the epsilon
below double precision.

**Sharing without copies.** A temporary typed view of an operand takes the shape and stride arrays of the dynamic array, and a result
gives its own back. This needs `InternalsVisibleTo("NDSharp")` in `Arrays`: the two packages are released together.

**Benchmarks** (before → after). `AddSmall` 165 ns, 536 B → 144 ns, 424 B; `AddFloat32` 1.14 → 0.97 ms; `MultiplyBroadcast`
1.92 → 1.54 ms; `Exp` 7.97 → 6.03 ms; `MatMul512` 47.9 → 14.9 ms (the parallel product of `Arrays`); `SumSmall` 132 → 137 ns, 360 →
464 B; `SliceSmall` 137 → 140 ns; `AddFloat64` 1.74 → 1.97 ms in the full run and 1.69, 1.68 ms measured alone. None is worse by more
than 10%.

**Tests.** NDSharp 707 (core), Frame 62, Mathema 19, Plot 46, the other four projects 35; MathemaSharp all projects, `Arrays.Tests` 61;
MatSharp 337; PlotSharp 252; PySharp 1719 (13 skipped), PySharp kernel 8 (1 skipped). All passed.

Not done: versions and packages (phase 7); `float16` sums are still accumulated in `float16`, while NumPy accumulates in `float32` (open
before this work).

## Phase 6: consumers (2026-12-13)

**PySharp CLR bridge.** Methods with a `params` array or span can be called from Python (`Transpose()`, `Reshape(2, 3)`).

**Wavelets.** The transforms moved to `Arrays/ArrayWavelets.cs`, generic. `float32` is computed in `float` (largest difference from the
former result 5.7e-6). Not compared with PyWavelets, which is not installed.

**`NDSharp.Frame`.** New generic kernels `Windows` (ported from pandas `aggregations.pyx`, BSD-3-Clause) and `Statistics.Comoments`.
Against pandas 3.0.6, 673 of 7 938 probed cases differed before; now none of 7 938, and none of 3 096 in a second probe
(`corr` and `cov` within 1e-12 relative). Causes: the rolling variance of pandas 3, infinities, floor division and modulo, integer
division by zero, masked zeros in `mean` and `var`, signed zeros. Sum, mean and median of negative zeros are `+0.0`, as in NumPy:
two expected values that recorded the former engine were updated.

**PlotSharp.** Colour limits use the shared quantile.

**MatSharp.** The decision to keep the kernels optional (M-14) is reversed: `MatSharpLib` references `Arrays`, `Kernels` and
`LinearAlgebra`, and `MatSharpLib.Kernels` is gone. Reductions and scans run on the kernels in single or double precision; LU, the new
shared Householder QR and the matrix product come from the shared libraries; broadcasting and the typed `GenericScalar<T>` product too.
Defects fixed on the way, against Octave 11.3.0: `prod`, `cumsum`, `cumprod`, `diff`, `var`, `any`, `all` of integers, single and
complex; `0 * Inf` in a matrix product; `qr(A, 0)`; `eps("single")` and `eps` of single values. Octave's own tests of the implemented
functions: 3 328 → 3 435 of 6 013, none lost. Differential cases: 567 of 578 equal, unchanged. A product in single precision can
differ from Octave in the last few `float` digits, because Octave's BLAS adds in another order.

The `inv` test of Octave for single input passed before only because the inverse was computed in `double` and the tolerance was the
`eps` of `double`: both were wrong.

## Phase 7: close (2026-12-13)

**A gap of phase 6.** PySharp and MatSharp reference `NDSharp.Frame`, `Wavelets`, `Plot` and `Image` as packages of a fixed version, so
their tests had run against the **old** packages, not the sources changed in phase 6. Before packing they were run against the sources
(temporary project references), and after packing against the new packages: PySharp 1721 passed (13 skipped), MatSharp 355.

**Generic Math.** `BoundaryTests` lists the files that may name `double`, `float` or `Complex`, each with its reason, and fails for any
other file and for an entry no longer needed; checked by adding an offending file. To close it, `Frame`'s rank moved to the new kernel
`Statistics.Rank`, and its running reductions and `clip` became generic. Defect found on the way: `rank` with `max` or `dense` and
`na_option` `top` or `bottom` disagreed with pandas in 16 of 60 combinations (a dense percentage could exceed 1).

**Benchmarks** (`TypedArraysBenchmarks`, against the baseline through NDSharp): `AddFloat64` 2.33 → 1.60 ms, `AddFloat32` 1.42 → 0.89,
`MultiplyBroadcast` 2.21 → 1.62, `Exp` 7.31 → 5.96, `MatMul512` 43.7 → 15.5, small arrays 132–150 ns → 53–84 ns; `SumAll` 333 → 345 µs,
`SumAxis0` 3.22 → 3.07 ms, `VarAxis1` 1.45 → 1.39. `AddTransposed` 2.34 → 2.68 ms (+14 %; the unchanged code itself later measured
2.50–2.59). A first run read `MultiplyBroadcast` 2.31 ± 0.61 ms and did not repeat. MatSharp has no benchmarks: its move to the shared
broadcasting is not measured. `TrainStep` was not measured again (`Neural` did not change).

**Packages.** 37 packages in `D:\Dev\NuGetLocalFeed`. Not packed: the notebook kernel plugins of NDSharp, MatSharp and PySharp, which
need JupyterSharp packages not yet packed, and `PlotSharp.Gallery`.

**Clean room.** `ops/VerifyNet11Packages.cs` now references the released libraries at exact versions, restores into an empty cache and
checks the typed view, `Decimal128`, the rank of `Frame`, numpy, pandas and pywt from PySharp, and MatSharp's solve and QR. Passed.

## AddTransposed looked at again (2026-12-16 and 17)

The +14 % of phase 7 was mostly the machine: the original code (`MathemaSharp` 07a5df9 with `NDSharp` 4dfe9a2), built again and run next to
the current one, measured 2.58 ms, not the recorded 2.34; `NDArray<T>` 2.67 ms and `NDSharp` over it 2.72 (+3 % and +5 %, one quiet
round). Tried: length and strides of the walker in locals, with and without a span over each row. In a loop on a reused buffer it was
about 30 % faster; in `AddTransposed`, which allocates 8 MB per call and reads one operand across its rows, it was not (slower in one
form, equal in the other). Not kept. Compare only runs made together on the same machine.
