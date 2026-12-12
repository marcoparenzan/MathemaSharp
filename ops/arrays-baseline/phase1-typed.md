# Typed array against the baseline (2026-12-12)

`TypedArraysBenchmarks` on `NDArray<T>` directly, same data as the baseline through NDSharp ([benchmarks.md](benchmarks.md)). No dynamic
dispatch yet: NDSharp will add its own when it delegates (phase 5).

| Case | Baseline (NDSharp) | `NDArray<T>` | Allocated, baseline → typed |
|---|---:|---:|---|
| AddFloat64 | 2.33 ms | 1.72 ms | 8.0 MB → 8.0 MB |
| AddFloat32 | 1.42 ms | 0.94 ms | 4.0 MB → 4.0 MB |
| MultiplyBroadcast | 2.21 ms | 1.47 ms | 8.0 MB → 8.0 MB |
| AddTransposed | 2.34 ms | 2.52 ms | 8.0 MB → 8.0 MB |
| Exp | 7.31 ms | 6.55 ms | 8.0 MB → 8.0 MB |
| SumAll | 333 µs | 379 µs | 362 B → 128 B |
| SumAxis0 | 3.22 ms | 2.49 ms | 17 kB → 16 kB |
| VarAxis1 | 1.45 ms | 1.36 ms | 17 kB → 17 kB |
| MatMul512 | 43.7 ms | 16.3 ms (rows shared among threads) | 2.1 MB → 2.1 MB |
| AddSmall | 150 ns | 82 ns | 536 B → 256 B |
| SumSmall | 135 ns | 35 ns | 360 B → 128 B |
| SliceSmall | 132 ns | 50 ns | 744 B → 240 B |

`SumAll` and `AddTransposed` read above the baseline. In a later run of the **unchanged NDSharp code** they measured 377 µs and 2.50–2.59 ms,
so the machine had moved by as much. The kernel sum before and after this phase, alternated four times in one program: best 295–391 µs
against 301–340 µs, same result.

`SumSmall` was 200 ns and 864 B at first: LINQ in the bookkeeping of the reductions. Removed.
