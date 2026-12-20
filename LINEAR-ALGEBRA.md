# Linear algebra in MathemaSharp

What the library offers for linear algebra, organised by the type that offers it. Everything is generic over the number type; the
decompositions need an IEEE 754 type (`float`, `double`, `Half`, `Decimal32/64/128`), because they divide and take square roots.
`System.Decimal` is not one.

## Arrays: the operations on the data (`MathemaSharp.Arrays`)

`NDArray<T>.MatMul` is the matrix product, `Transpose()` returns a view without copying, `Combine.Identity<T>(n)` builds the identity.
These work for integers and `decimal` too; integer products are not protected from overflow. `MathemaSharp.Kernels.LinearKernels` has
the product on flat arrays, serial and parallel. It is not a binding to an optimised BLAS.

```csharp
using MathemaSharp.Arrays;
var a = NDArray<double>.From(new double[,] {{1, 2}, {3, 4}});
var squared = a.MatMul(a);       // [[7,10],[15,22]]
var transposed = a.Transpose();  // a view
```

## Norms and small matrices (`MatrixAlgebra`)

| Method | Computes | On [3, −4] or diag(3, −4) |
|---|---|---|
| `NormL1<T>` | sum of the absolute values | 7 |
| `NormL2<T>` | Euclidean length | 5 |
| `NormInfinity<T>` | largest absolute value | 4 |
| `FrobeniusNorm<T>` | root of the sum of the squares of all entries | 5 |

`NormL2` and `FrobeniusNorm` use `T.Hypot`, so that squaring does not overflow early. The norm of an empty vector is zero. A norm of a
vector of features is not by itself a similarity: cosine similarity divides the dot product by both lengths, and zero vectors need a rule.

`Determinant2x2` and `Inverse2x2` cover the 2×2 case only. The inverse scales the matrix first and rejects non-finite entries and nearly
singular matrices (scaled determinant within 32 ULP of 1); this is a safeguard, not a condition number.

## Solving linear systems

Solve a system rather than forming an inverse.

- **Square systems:** `LuFactorization<T>` (partial pivoting) gives `Solve`, `Determinant` and `Inverse`, and can be reused for many right
  sides. `Create` rejects singular and nearly singular matrices (pivot ≤ n × ULP after global scaling).
- **Least squares:** `MatrixAlgebra.LeastSquares` and `HouseholderQr` (QR with LAPACK's sign conventions), for independent columns.
- **With a diagnosis:** `LinearSystemDiagnostics.Solve` returns the solution with its relative residual.

```csharp
using MathemaSharp.Arrays;
using MathemaSharp.LinearAlgebra;
var a = NDArray<double>.From(new double[,] {{0,2,1}, {1,1,0}, {2,0,1}});
var lu = LuFactorization<double>.Create(a);
var x = lu.Solve(new double[] {7,3,5});   // [1,2,3]
var det = lu.Determinant();               // -4
```

## Complex matrices

`ComplexLinearAlgebra` has LU, solve, determinant, QR, least squares and the reduced singular value decomposition for `Complex<T>`, on flat
arrays by rows. Pivots and signs follow LAPACK. This is what circuits in alternating current need.

```csharp
using System.Numerics;
using MathemaSharp.LinearAlgebra;
Complex<double> i = new(0, 1), one = new(1, 0), zero = new(0, 0);
Complex<double>[] a = [one, i, i, one + one], b = [one, zero];
var pivots = new int[2];
bool singular = ComplexLinearAlgebra.Lu<double>(a, 2, pivots);       // a now holds L and U
ComplexLinearAlgebra.LuSolve<double>(a, 2, pivots, b, columns: 1);   // b now holds x = [2/3, -i/3]
```

## Eigenvalues and singular values

- `DenseLinearAlgebra.SymmetricEigen` for real symmetric matrices, such as a covariance matrix.
- `GeneralEigen.Solve` for general matrices: a real matrix can have complex eigenvalues, and need not be diagonalisable.
- `DenseLinearAlgebra.ThinSvd` for the reduced singular value decomposition A = UΣVᵀ. Keeping the r largest singular values gives the
  best approximation of rank r; this is what compression and principal component analysis use. Do not compute it through AᵀA, which
  squares the condition number.

These work on flat row-major arrays and are the routines behind `numpy.linalg` in NDSharp.

## Limits

No sparse matrices and no optimised BLAS or LAPACK binding. Overflow and underflow stay possible in the chosen format, in particular for
determinants. The tests are in `src/tests/MathemaSharp.LinearAlgebra.Tests` and `MathemaSharp.TimeSeries.Tests`.
