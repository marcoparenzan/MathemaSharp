# Time-series forecasting: from ideas to the factory

> A history of the ideas of forecasting, from baseline forecasts to *foundation models*, with the formulas of the classic techniques, their realisation in .NET 11 with **Generic Math** (`float`, `double`, `Half`, `Decimal32/64/128`), and **industrial IoT** scenarios: people who acquire data and signals from automation and must produce KPIs, dashboards and answers to customers.

Written in English (translated from the Italian original on 2026-10-30; the Italian text is in the git history). The formulas use KaTeX (`$…$`), which VS Code and GitHub render. The mdBook-format summary is in [SUMMARY.md](SUMMARY.md). The file and folder names are still the Italian ones, so that the links keep working.

## How it is organised

| Part | Contents | Where |
|---|---|---|
| **I · The formulas and their realisation** | for each technique: formula, code, test, limits. 10 chapters | [`00-formule-e-libreria/`](00-formule-e-libreria/README.md) |
| **II · The library** | which library, use function by function, **overlap with NumPy in PySharp**, examples in C# and PySharp | [`01-libreria/`](01-libreria/README.md) |
| **III · The scenarios** | theory in the field: A cold-storage warehouse, D photovoltaic park (B, C, E later) | [`scenari/`](../../scenari/README.md) |
| **IV · Catalogue and theory cards** | what the library does, by theme, and a card for each method | [CATALOG.md](CATALOG.md), [theory](theory/README.md) |

## For the reader

- **Whoever wants to understand the mathematics**: Part I, in order. The chapters can also be read separately.
- **Whoever wants to use the library**: Part II, then the [library tour](01-libreria/04-esempi.md) in C# and in PySharp.
- **Whoever works on a plant**: the [scenarios](../../scenari/README.md). Each starts from PLC signals and ends with KPIs, dashboard and the answer to a customer's question.
- **Whoever wants to know what exists**: the [catalogue](CATALOG.md).

## What is not yet done

- Theory cards exist for 18 methods; several describe methods that have no code (see [theory](theory/README.md)).
- Scenarios **B, C and E** are only described in the [scenario index](../../scenari/README.md).

## Automatic verifications

- `dotnet test src/MathemaSharp.slnx -c Release`: the tests on the mathematical identities in every format, and those that the C# and PySharp notebooks **print the same numbers**.
- `pwsh scripts/run-notebooks.ps1`: rebuilds and runs all the notebooks.
