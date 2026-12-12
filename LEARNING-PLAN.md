# Machine learning in MathemaSharp — plan

Starting point: an infographic of nine AI algorithms (third-party material, not included). Approved on 2026-12-12.

## Goal and limits

Correct, readable and verified implementations in Generic Math. They do not compete with PyTorch, LightGBM or FAISS on speed and scale: real models stay with `PySharp.Torch` (TorchSharp/libtorch). Transformers and diffusion models are in scope at teaching size only; foundation models are not.

## Where things go

| Library | Content |
|---|---|
| `MathemaSharp.Kernels` (existing) | softmax, log-sum-exp, 2-D convolution, a faster `MatMul` |
| `MathemaSharp.Learning` (new) | what needs no automatic differentiation: trees, matrix factorisation, vector search, BPE, tabular reinforcement learning |
| `MathemaSharp.Neural` (planned) | a small tensor (buffer + shape), reverse-mode differentiation, layers, optimisers, attention, diffusion |

NDSharp depends on MathemaSharp, never the opposite: the tensor of `MathemaSharp.Neural` cannot be `NDArray`.

## Phases

- [x] **0 · Perimeter.** This plan, the roadmap, the conventions: rows are observations, seeds are explicit, `float`/`double` to train and the decimal formats to check.
- [ ] **1 · Trees and factorisation.**
  - [x] Regression trees and gradient boosting (squared error, logistic, quantile), notebook `Learning/01-gradient-boosting`.
  - [x] Matrix factorisation for collaborative filtering (ALS and SGD), notebook `Learning/02-collaborative-filtering`.
  - [ ] Package in the local feed, with `MathemaSharp.Kernels` and `MathemaSharp.LinearAlgebra`, the ecosystem gate and a clean-room restore.
- [ ] **2 · Backpropagation.** Tensor, reverse mode, dense layers, SGD and Adam. The neural phases (4, 5 and the second half of 6) depend on it.
- [ ] **3 · Faster `MatMul`.** SIMD along the columns and parallel rows, without FMA, should keep the order of the sums and so the same bits: to be proved by tests, then measured.
- [ ] **4 · Convolutional networks.** Convolution, pooling, a small digit classifier.
- [ ] **5 · BPE and transformer.** The tokenizer feeds a very small GPT.
- [ ] **6 · Reinforcement learning and diffusion.** Q-learning, then policy gradient; diffusion on 2-D points, then tiny images.
- [ ] **7 · Vector search.** Exact search, then HNSW. Independent: it can come earlier.

A phase is closed by tests, an executed notebook, the documents, the ecosystem gate and a package in the local feed.

## How each part is checked

| Part | Check |
|---|---|
| Trees, boosting | frozen predictions of scikit-learn 1.5.2 and XGBoost 2.1.3 (done) |
| Factorisation | the closed form on a complete table (soft-thresholded SVD), zero gradient at convergence, prediction of hidden cells (done) |
| Gradients | finite differences, also in `Decimal128`; TorchSharp |
| BPE | a known tokenizer on the same merges |
| HNSW | recall against the exact search |
| Reinforcement learning | the exact solution of small problems |
