# What the library does, by theme

Status: ✅ implemented, with tests of its properties · ◐ in part. What is not listed is not implemented. Cards that describe a
method without code (LSTM, DeepAR, transformers and others) are in [theory](theory/README.md).

## Smoothing and baselines

| Theme | Status | Library | Text |
|---|---|---|---|
| [Mean, naive and seasonal naive forecasts](theory/smoothing/baseline-forecasts/README.md) | ✅ | `ReferenceForecasts`, `Accuracy` | [ch. 3](00-formule-e-libreria/03-riferimenti-e-metriche.md) |
| [Simple, Holt and Holt-Winters smoothing](theory/smoothing/exponential-smoothing/README.md) | ✅ | `ExponentialSmoothing` | [ch. 5](00-formule-e-libreria/05-smoothing.md) |
| [Damped trend](theory/smoothing/damped-trend/README.md) | ✅ | `ExponentialSmoothing.Holt(…, phi)` | [ch. 5](00-formule-e-libreria/05-smoothing.md) |

## Stochastic models

| Theme | Status | Library | Text |
|---|---|---|---|
| [Autoregression](theory/stochastic/autoregression/README.md) | ✅ | `ArModel`, `SeriesStatistics` | [ch. 4](00-formule-e-libreria/04-ar-arima.md) |
| [ARIMA](theory/stochastic/arima/README.md) | ◐ Hannan-Rissanen only, not exact maximum likelihood | `ArimaModel` | [ch. 4](00-formule-e-libreria/04-ar-arima.md) |
| [Vector autoregression](theory/stochastic/var/README.md) | ✅ | `VarModel` | [ch. 7](00-formule-e-libreria/07-var.md) |
| [GARCH](theory/stochastic/arch-garch/README.md) | ◐ Gaussian GARCH(1,1) only | `Garch11` | [ch. 8](00-formule-e-libreria/08-garch.md) |

## State, components and structure

| Theme | Status | Library | Text |
|---|---|---|---|
| [Kalman filter](theory/state-and-components/kalman-filter/README.md) | ✅ | `KalmanFilter` | [ch. 6](00-formule-e-libreria/06-kalman.md) |
| [STL decomposition](theory/state-and-components/stl/README.md) | ✅ | `Stl` | [ch. 9](00-formule-e-libreria/09-stl-loess.md) |
| Components as a representation of the history | ✅ | `Stl` | [ch. 9](00-formule-e-libreria/09-stl-loess.md) |
| Patches of the history | ◐ complete windows with a stride, no padding or embedding | `HistoryPatches.Extract` | [analysis](../../TIMESERIES.md) |
| Frequency domain | ◐ a direct O(N²) transform in the time-series library | `Signals.Dft`; `ArrayFourier` in `MathemaSharp.Arrays` |  |
| Convolution of the history | ◐ moving averages only, no CNN | `Stl` low-pass filter |  |

## Learning from features

| Theme | Status | Library | Text |
|---|---|---|---|
| [Trees on lag features](theory/machine-learning/lag-feature-trees/README.md) | ◐ gradient-boosted trees, no helper for the lags | `MathemaSharp.Learning` |  |
| Linear map from a window or a known input to the future | ◐ a regression, used in scenario D | `MatrixAlgebra.LeastSquares` | [ch. 10](00-formule-e-libreria/10-algebra-e-simulazione.md) |

## Forecasts and their evaluation

| Theme | Status | Library | Text |
|---|---|---|---|
| Recursive multi-step forecasts | ✅ | `ArModel.Forecast`, `ArimaModel.Forecast`, smoothing |  |
| Point forecasts, quantiles and intervals | ✅ | `SeriesStatistics.Quantile`, `Accuracy.PinballLoss`, `Accuracy.IntervalCoverage` | [API](01-libreria/02-uso-e-funzioni.md) |
| Sampled trajectories | ◐ block resampling in the notebook of scenario D | — |  |
| Rolling-origin evaluation | ✅ | `RollingOrigin.Evaluate` |  |
| Scaled errors against a baseline | ◐ | `Accuracy.Mase` | [ch. 3](00-formule-e-libreria/03-riferimenti-e-metriche.md) |

