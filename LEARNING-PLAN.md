# Machine learning in MathemaSharp — plan

Starting point: an infographic of nine AI algorithms (third-party material, not included). Approved on 2026-12-12.

## Goal and limits

Correct, readable and verified implementations in Generic Math. They do not compete with PyTorch, LightGBM or FAISS on speed and scale: real models stay with `PySharp.Torch` (TorchSharp/libtorch). Transformers and diffusion models are in scope at teaching size only; foundation models are not.

## Where things go

| Library | Content |
|---|---|
| `MathemaSharp.Kernels` (existing) | a faster `MatMul` |
| `MathemaSharp.Learning` (new) | what needs no automatic differentiation: trees, matrix factorisation, vector search, BPE, tabular reinforcement learning |
| `MathemaSharp.Neural` (new) | a small tensor (buffer + shape), reverse-mode differentiation, softmax, convolution, layers, optimisers, attention, diffusion, policy gradient |

Changed during the work: softmax and convolution stayed in `Neural`, where their gradients are, instead of going to `Kernels`.

NDSharp depends on MathemaSharp, never the opposite. Since the arrays work, `MathemaSharp.Neural` computes on `MathemaSharp.Arrays.NDArray<T>`, the typed array under NDSharp.

## Phases

- [x] **0 · Perimeter.** This plan, the roadmap, the conventions: rows are observations, seeds are explicit, `float`/`double` to train and the decimal formats to check.
- [x] **1 · Trees and factorisation.** `GradientBoosting`, `MatrixFactorization`; notebooks `Learning/01` and `02`. Packaged (`Kernels` preview.2, `Learning` preview.1).
- [x] **2 · Backpropagation.** Tensor, reverse mode, dense layers, SGD and Adam; notebook `Learning/03`.
- [x] **3 · Faster `MatMul`.** SIMD along the columns and parallel rows, same bits; measured on 8 cores.
- [x] **4 · Convolutional networks.** Convolution, pooling, synthetic digits; notebook `Learning/04`.
- [x] **5 · BPE and transformer.** `BpeTokenizer`, `TinyGpt`; notebook `Learning/05`.
- [x] **6 · Reinforcement learning and diffusion.** Value iteration, Q-learning, REINFORCE; diffusion on points and 8×8 pictures; notebooks `Learning/06` and `07`.
- [x] **7 · Vector search.** Exact search and HNSW; notebook `Learning/08`.

The ecosystem gate has been green since 2026-12-12.

## How each part is checked

| Part | Check |
|---|---|
| Trees, boosting | frozen predictions of scikit-learn 1.5.2 and XGBoost 2.1.3 (done) |
| Factorisation | the closed form on a complete table (soft-thresholded SVD), zero gradient at convergence, prediction of hidden cells (done) |
| Gradients, optimisers | frozen values of PyTorch 2.5.1; finite differences, also in `Decimal128` (done) |
| BPE | token ids of Hugging Face tokenizers 0.21.0 with the same merges (done) |
| HNSW | recall against the exact search (done) |
| Reinforcement learning | the exact solution of small problems (done) |
