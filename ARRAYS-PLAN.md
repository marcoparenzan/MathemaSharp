# One array, two faces — plan

Status: **phases 0 to 7 done** (2026-12-13). Merged into `main` of MathemaSharp, NDSharp, PySharp, MatSharp and PlotSharp (not pushed); the packages are in the local feed and on <https://nuget.marcoparenzan.com/v3/index.json>. Diary: [ARRAYS-LOG.md](ARRAYS-LOG.md).

## Rules for this work

- Correctness and clean design come first. Dependencies, earlier decisions and public APIs may change: the suite has no external users yet.
- Coherence and long-term efficiency decide between alternatives, ahead of the size of the change.
- **Generic Math, always.** Every algorithm is generic over the Generic Math interfaces. No algorithm is written for `double` or `float` only, and none switches on the element type inside. The only dispatch on a runtime type is the single one at the dynamic boundary. A SIMD path for some types is allowed when it sits behind the generic signature and gives the same results.
- Nothing is released (merged to `main` of the four repositories, packed to the feed) until everything holds together.
- Expected numerical results do not change. When a test has to change because an API moved, its expected values stay.

## Goal

Every n-dimensional algorithm is written once, in a statically typed array. The dynamic, NumPy-like array is a thin face over it: it decides the element type once, at the boundary, and delegates.

This replaces the decision recorded in [ARCHITECTURE.md](ARCHITECTURE.md) ("Numbers and NDSharp") not to merge the two. That section already said the duplications had to be extracted into a common core once they became real. They have.

## Inventory (from the sources, 2026-12-12)

### Array types

| Type | Where | What it is | Fate |
|---|---|---|---|
| `NDArray` | NDSharp | runtime `DType`, `System.Array` buffer, element strides, views, broadcasting | stays, as the dynamic face |
| `ArrayView<T>` | NDSharp | typed view: shared buffer, signed or zero strides, offset, bounds checked; no operations. Used by the PySharp and MatSharp bridges | **becomes the core of the typed array** |
| `NDArray<T>` | NDSharp | typed, `INumber<T>`, copies on creation; own `Slice`, `Transpose`, `Add`, `Sum`, `Dot`, `MatMul`. Used by `NDSharp.Mathema` and tests | removed |
| `Tensor<T>` | MathemaSharp.Neural | autodiff node with its own row-major storage and shape rules | keeps the gradient, loses the storage |

Other representations:

- `T[,]` in the public API of LinearAlgebra, Learning, TimeSeries, Fluids, Geometry, Kernels and Quantum.
- `Mat` in MatSharp: column-major `double[]`, already exposed without copying as `ArrayView<double>`.
- `ComplexMatrix<T>` (Quantum), and the fixed-size `Matrix3/4<T>` and `Vector2/3<T>` (Geometry).
- TorchSharp tensors in `PySharp.Torch`: external, out of scope.

### Operations written more than once

| Operation | Copies today | Destination |
|---|---|---|
| Broadcasting | `NDSharp/Broadcasting.cs`; inline in `NDArray<T>.Add`; a restricted form in `Tensor<T>` | Arrays |
| Walking strided data | `RowWalker`; a division-and-remainder loop per element in `NDArray<T>`; `Lane` (Kernels) | Arrays, over `Lane` |
| Elementwise loops | `NDSharp/Elementwise.cs`; `NDArray<T>.Add`; `Tensor.Ops.cs` | Arrays |
| Matrix product | `Kernels.Products` (used by NDSharp and Neural); a triple loop in `NDArray<T>.MatMul`; `MatrixAlgebra.Multiply`; MatSharp `LinAlg.MatMul` | Kernels |
| Reductions | `Kernels.Reductions` (used by NDSharp through `KernelPath`); own loops in `NDArray<T>.Sum` and `Tensor<T>.Sum`, `Mean` | Kernels |
| LU, QR, solve, inverse, determinant | `MathemaSharp.LinearAlgebra` (used by NDSharp); MatSharp `LinAlg.cs`, which calls none of the shared libraries | LinearAlgebra |
| FFT | `Kernels.Fourier` (used by NDSharp); `MathemaSharp.Core/Signals.*` | to decide after comparing their contracts |

Already shared and left as they are: NDSharp reductions, scans, sorting, statistics and decompositions call Kernels and LinearAlgebra.

Not yet read in detail, so not yet classified: `Indexing.cs`, `np.Shape.cs`, `np.Creation.cs`, `Cast.cs`, the `T[,]` users in TimeSeries and Fluids, `ComplexMatrix<T>`, the MatSharp builtins outside `LinAlg.cs`. Phase 0 completes this.

## What .NET already offers

Probed on 2026-12-12 with `System.Numerics.Tensors` 11.0.0 (program in `D:\Dev\BuildArtifacts\tmp\arrays-spike`).

| Question | Result |
|---|---|
| `Tensor<T>` over an existing array, with offset, column-major or zero strides | yes, no copy |
| Negative strides (`a[::-1]`) | **no**: rejected |
| Rank 0 (a scalar) | **no**: an empty shape gives rank 1 |
| Sum over an axis; matrix product | **not found** in `Tensor` |
| `bool`, `long`, `Decimal128`, `Half`, `Complex<Decimal128>` | accepted |
| `TensorPrimitives` | generic over Generic Math, over spans |
| Float sum of 1 000 000 × 0.1 | 100060 with `TensorPrimitives`, 100958 sequential: the order of the sum differs |
| C# extension operators constrained on an unconstrained container | work |

Conclusions:

- **`Tensor<T>` cannot be the typed array**: NumPy semantics need negative strides and rank 0. We write `NDArray<T>`, and offer a zero-copy conversion to `Tensor<T>` when the strides allow it.
- **`TensorPrimitives` belongs inside `Kernels`** for elementwise work on contiguous spans, after measuring it against the present loops. It does not replace reductions whose result depends on the order of the sum.

## Generic Math everywhere

### The rule

Every computation is generic over the Generic Math interfaces. `double`, `float` or the `Complex` of `double` may appear only at a **boundary**, and every boundary is named in a list:

| Boundary | Why it cannot be generic |
|---|---|
| Values of an interpreted language (Python `float`, MATLAB class `double`) | the language defines the type |
| Calls into external libraries (OpenCV, Skia, TorchSharp) and .NET date and time types | their signatures define the type |
| Facades for hosts that cannot call generic methods (`TimeSeries/Interop.cs`) | one line each, delegating to the generic code with `T = double` |
| `System.Numerics.Complex`, the `double`-only complex type of .NET (NDSharp `complex128`); `double` probabilities of quantiles, which is what NumPy and MATLAB use | members that forward to the generic code with `T = double` |
| Device coordinates in drawing, after all data have been processed | pixels |

A boundary converts and calls; it computes nothing. Measured constants written as literals (wavelet filters, physical constants) keep the precision they were published with, also in `Decimal128`.

A test keeps the rule true after the work: it fails when `double`, `float` or the non-generic `Complex` appears in a file that is not on the boundary list.

### What is not generic today

Lines outside comments that mention `double`, `float` or the non-generic `Complex` (a text count, 2026-12-12: it measures where to look, not how much is wrong).

| Project | Lines | Known work | Phase |
|---|---|---|---|
| `Kernels` | 63 | done: FFT and complex order on `Complex<T>`, quantile positions in their own type | 1 ✓ |
| `LinearAlgebra` | 84 | done: general eigenvalues on `Complex<T>`; what is left is a forwarder for `System.Numerics.Complex` and tolerance constants converted into `T` | 4 ✓ |
| `Neural` | 50 | done: data and hyperparameters in `T`; what is left are `Random` draws and published constants, converted where they are read | 3 ✓ |
| `Learning` | 29 | done: reinforcement learning generic; boosting fractions, quantile level and initial score in `T` | 4 ✓ |
| `TimeSeries` | 62 | checked: the `Interop` facade (boundary), constants converted by `Num.C`, one random draw, one window length | 4 ✓ |
| `Core`, `Geometry`, `Fluids` | 21 | read: physical constants and published tables, converted where read; the contour magnitude guard now compares in `T` | 4 ✓ |
| `Quantum` | 0 | already generic | none |
| `NDSharp` | 356 | done: elementwise, reductions, order statistics, sorting, products and `linalg` are generic (`float32` is computed in `float`). What is left are boundaries: `Generator` draws, histogram edges, `bincount` weights and covariance, which NumPy defines as `float64`; casts and printing | 5 ✓ |
| NDSharp complex product and quotient | | `System.Numerics.Complex` operators differ from NumPy in the last bits, in both precisions; `Complex<float>` does too. Own generic operations: fused multiply-add for the product, Smith's algorithm for the quotient, and NumPy's own reciprocal. Done: equal to NumPy bit by bit, special values included | 5 ✓ |
| `NDSharp.Frame` | 322 | done: windows, reductions, co-moments and column arithmetic through generic kernels and `np.*`; missing values, dates and labels stay in Frame | 6 ✓ |
| `NDSharp.Plot`, `PlotSharp` | 691 | done: contours and depth were already in `Geometry`, quantile limits now in `Kernels`; what is left draws: boundary | 6 ✓ |
| `NDSharp.Wavelets`, `.Mathema`, `.Image` | 135 | done: wavelets generic in `Arrays`; `Mathema` converts, `Image` wraps OpenCV: boundaries | 6 ✓ |
| MatSharp (three libraries) | 654 | done: reductions, scans, linear algebra, broadcasting and the typed matrix product on the shared libraries. Left: `Mat` stores every class as `double` (the MATLAB class is a boundary, but `int64` beyond 2^53 loses digits), and the loops listed under "Copies that remain" | 6 ✓ |
| PySharp libraries | 657 | checked: `numpy` and `pandas` delegate to NDSharp; the rest is the language or external libraries: boundary | 6 ✓ |

Not in scope unless the owner says otherwise: the code of the articles (`Articoli`), which shows specific types on purpose.

## Design

```
MathemaSharp.Kernels            loops over spans; no shapes; depends on nothing
        ^
MathemaSharp.Arrays             NDArray<T>: shape, strides, views, broadcasting, operations
        ^                 ^                  ^                    ^
   LinearAlgebra       Neural            Learning        NDSharp.NDArray (dynamic)
```

The direction between repositories does not change: NDSharp depends on MathemaSharp.

**Typed array.** `NDArray<T>` is a shared `T[]` with shape, strides and offset. It grows out of `ArrayView<T>`, which already has the validation and the zero-copy bridges. Column-major data is an ordinary case of strides, so MatSharp needs no special type.

**Constraints sit on operations, not on the container**, because the container must also hold `bool` and the `long` ticks of dates:

| Constraint on `T` | Operations |
|---|---|
| none | shape, views, reshape, indexing, concatenation |
| `INumberBase<T>` | arithmetic, sums, matrix product (includes `Complex`) |
| `INumber<T>` | order: minimum, maximum, sorting, quantiles |
| `IFloatingPointIeee754<T>` | exponential, roots, softmax, decompositions, gradients |

**Dynamic array.** `NDSharp.NDArray` keeps `DType`, buffer, shape and strides, and offers a zero-copy `NDArray<T>` over them. One dispatch helper replaces the repeated `switch` on `DType`. Only these remain in NDSharp: type promotion and NEP 50 weak scalars, casting rules, `bool` arithmetic, dates, `complex64` storage, `float16` behaviour, printing, the NumPy exception types and messages, the `np.*` surface.

**Autodiff.** The node holds an `NDArray<T>` value and an `NDArray<T>` gradient. Broadcasting becomes full, with the gradient summed over the broadcast axes.

## Phases

Each phase ends with all tests of the touched repositories green, no new warnings, and its rows of the Generic Math table closed.

- [x] **0 · Baseline and full inventory.** Read what is listed as not classified. Record test counts, gate report, benchmarks (elementwise, reductions, matrix product, small arrays, `Tensor<T>` training step, `TensorPrimitives` against the present loops) and result fingerprints. Check `Complex<float>` for `complex64`.
- [x] **1 · `MathemaSharp.Arrays`.** Container, views, broadcasting, walker, elementwise, reductions, products. Tests in `float`, `double`, `Decimal128`, `Complex`, `bool`, `long`; property tests over strides against a naive reference.
- [x] **2 · Retire the old typed types.** `ArrayView<T>` and `NDArray<T>` of NDSharp replaced; bridges in `NDSharp.Mathema`, PySharp and MatSharp updated.
- [x] **3 · Neural on Arrays.** Same PyTorch references and finite differences; new references for the broadcasting cases that are new.
- [x] **4 · `T[,]` leaves the public APIs:** LinearAlgebra and Learning first, then TimeSeries, Quantum, Geometry (contours), and Fluids last, against its benchmarks.
- [x] **5 · NDSharp delegates,** one family at a time: shapes and views, elementwise, reductions, products, the rest. Same NumPy expectations; delete each old loop in the same step.
- [x] **6 · Consumers.** PySharp (CLR bridge: `params` arrays and spans), MatSharp onto the shared libraries, `NDSharp.Frame`, `Plot`, `Wavelets`; `Image` and notebook kernels checked, no change needed.
- [x] **7 · Close.** Documents, new versions, packages in the local feed, clean-room restore, ecosystem gate.

Work goes on one branch per repository (MathemaSharp, NDSharp, PySharp, MatSharp). They are merged together.

## Copies that remain, and why

| Where | What | Why it stays |
|---|---|---|
| MatSharp builtins | sorting and set functions, `interp1`, `polyval`, `conv`, `mode`, `cumtrapz` | MATLAB rules on order, shapes and ties; not moved yet |
| `NDSharp.Frame/Binning.cs` | its own even spacing and binary search | pandas edge rules |
| `MatrixAlgebra.LeastSquares` | a second QR | it detects rank deficiency, `HouseholderQr` does not |
| `MathemaSharp.Core/Signals.*` and `Kernels.Fourier` | two FFTs | contracts not compared yet |
| `NDSharp/Fft.cs` | computes in `complex128` for every input | NumPy 2 keeps single precision: a difference, not yet changed |

## Done means

1. All test suites and the ecosystem gate are green.
2. No algorithm in the table above exists in two copies, except where this document records why.
3. No benchmark is worse by more than 10 % without an explanation accepted by the owner. The stopwatch timings of phase 0 move by up to 50 % between runs and cannot show this: phase 1 starts by measuring the same cases with BenchmarkDotNet, on the unchanged code.
4. The documents describe the new layering, and the old decision is marked as replaced.
5. The Generic Math test passes, and the boundary list contains only the cases of the rule.

Where this stands: 1, 2 and 4 hold. For 3, see "Phase 7" in the diary: one case is 14 % above the first measurement of the unchanged code
and within 7 % of its later ones; the owner has not accepted it yet. For 5, the test is `BoundaryTests` in `Kernels.Tests` and
`NDSharp.Tests`; two cases go beyond the table of the rule and are for the owner to accept: `NDSharp.Frame` stores pandas' `float64`
as the dynamic arrays store a dtype, and the transforms of `NDSharp.Fft` are `complex128` only.

## Risks

- **NumPy behaviour is in the details** of loops: order of sums, NaN, overflow, `float16`. Delegating must not move them into the generic layer by accident. The fingerprints of phase 0 are the guard.
- **Error messages.** NDSharp and PySharp expose NumPy-like exceptions; the typed layer throws .NET ones. NDSharp validates first.
- **Small arrays.** An interpreter does many tiny operations; extra allocations per operation would show. Measured in phase 0.
- **Size.** The core of NDSharp is about 7 300 lines; a good part of it changes.

## Choices

Taken from the owner's criteria (coherence, long-term efficiency, Generic Math).

| # | Choice | Reason |
|---|---|---|
| 1 | Library `MathemaSharp.Arrays`, type `NDArray<T>`, paired with the dynamic `NDSharp.NDArray` | one name, static or dynamic; no clash with the `Tensor<T>` of .NET |
| 2 | The autodiff node is `Variable<T>` | it is not an array: it holds one, and its gradient |
| 3 | `T[,]` leaves the public APIs; one explicit conversion, `NDArray<T>.From` | one signature per function; rows and sub-matrices without copies |
| 4 | TimeSeries, Fluids, Quantum and Geometry move too; `Matrix3/4<T>` and `Vector2/3<T>` stay | leaving them would fill them with conversions; fixed-size types are a different thing |
