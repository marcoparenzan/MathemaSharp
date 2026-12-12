// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using MathemaSharp.Kernels;

namespace MathemaSharp.Neural;

public sealed partial class Tensor<T>
{
    static T C(double v) => T.CreateChecked(v);

    // ---------- element by element ----------

    /// <summary>The right operand has the same shape, or the shape of the last dimensions of the left one, or one element.</summary>
    void CheckBroadcast(Tensor<T> b)
    {
        if (b.Length == 1) return;
        if (b.Rank > Rank || !Shape[^b.Rank..].SequenceEqual(b.Shape))
            throw new ArgumentException($"Shape [{string.Join(",", b.shape)}] cannot be repeated over [{string.Join(",", shape)}].");
    }

    public Tensor<T> Add(Tensor<T> b) => Binary(b, static (x, y) => x + y, static (_, _) => T.One, static (_, _) => T.One);
    public Tensor<T> Subtract(Tensor<T> b) => Binary(b, static (x, y) => x - y, static (_, _) => T.One, static (_, _) => -T.One);
    public Tensor<T> Multiply(Tensor<T> b) => Binary(b, static (x, y) => x * y, static (_, y) => y, static (x, _) => x);

    public static Tensor<T> operator +(Tensor<T> a, Tensor<T> b) => a.Add(b);
    public static Tensor<T> operator -(Tensor<T> a, Tensor<T> b) => a.Subtract(b);
    public static Tensor<T> operator *(Tensor<T> a, Tensor<T> b) => a.Multiply(b);

    Tensor<T> Binary(Tensor<T> b, Func<T, T, T> f, Func<T, T, T> da, Func<T, T, T> db)
    {
        CheckBroadcast(b);
        var y = new T[Length];
        int m = b.Length;
        for (int i = 0; i < y.Length; i++) y[i] = f(Data[i], b.Data[i % m]);
        var a = this;
        return Node(y, shape, [a, b], o =>
        {
            T[] g = o.Grad;
            if (a.RequiresGrad) { var ga = a.Grad; for (int i = 0; i < g.Length; i++) ga[i] += g[i] * da(a.Data[i], b.Data[i % m]); }
            if (b.RequiresGrad) { var gb = b.Grad; for (int i = 0; i < g.Length; i++) gb[i % m] += g[i] * db(a.Data[i], b.Data[i % m]); }
        });
    }

    /// <summary>Applies f to every element; <paramref name="df"/> receives the input and the output.</summary>
    Tensor<T> Map(Func<T, T> f, Func<T, T, T> df)
    {
        var y = new T[Length];
        for (int i = 0; i < y.Length; i++) y[i] = f(Data[i]);
        var a = this;
        return Node(y, shape, [a], o =>
        {
            T[] g = o.Grad, ga = a.Grad;
            for (int i = 0; i < g.Length; i++) ga[i] += g[i] * df(a.Data[i], o.Data[i]);
        });
    }

    public Tensor<T> Scale(T factor) => Map(x => x * factor, (_, _) => factor);
    public Tensor<T> Relu() => Map(static x => T.Max(x, T.Zero), static (x, _) => x > T.Zero ? T.One : T.Zero);
    public Tensor<T> Tanh() => Map(static x => T.Tanh(x), static (_, y) => T.One - y * y);
    public Tensor<T> Sigmoid() => Map(static x => T.One / (T.One + T.Exp(-x)), static (_, y) => y * (T.One - y));
    public Tensor<T> Exp() => Map(static x => T.Exp(x), static (_, y) => y);
    public Tensor<T> Log() => Map(static x => T.Log(x), static (x, _) => T.One / x);
    public Tensor<T> Square() => Map(static x => x * x, static (x, _) => x + x);

    /// <summary>The Gaussian error linear unit in its tanh form (Hendrycks and Gimpel, 2016).</summary>
    public Tensor<T> Gelu()
    {
        T half = C(0.5), k = C(Math.Sqrt(2 / Math.PI)), c = C(0.044715);
        return Map(x => half * x * (T.One + T.Tanh(k * (x + c * x * x * x))), (x, _) =>
        {
            T t = T.Tanh(k * (x + c * x * x * x));
            return half * (T.One + t) + half * x * (T.One - t * t) * k * (T.One + C(3) * c * x * x);
        });
    }

    // ---------- reductions and shapes ----------

    public Tensor<T> Sum() => Reduce(T.One);
    public Tensor<T> Mean() => Reduce(T.One / T.CreateChecked(Length));

    Tensor<T> Reduce(T weight)
    {
        T s = T.Zero;
        foreach (T x in Data) s += x;
        var a = this;
        return Node([s * weight], [1], [a], o => { T g = o.Grad[0] * weight; var ga = a.Grad; for (int i = 0; i < ga.Length; i++) ga[i] += g; });
    }

    /// <summary>Mean of the squared differences from a target of the same shape.</summary>
    public Tensor<T> MeanSquaredError(Tensor<T> target)
    {
        if (!Shape.SequenceEqual(target.Shape)) throw new ArgumentException("The target must have the same shape.", nameof(target));
        return Subtract(target).Square().Mean();
    }

    public Tensor<T> Reshape(params int[] newShape)
    {
        long n = 1;
        foreach (int d in newShape) n *= d;
        if (n != Length || newShape.Length == 0) throw new ArgumentException("The new shape must hold the same elements.", nameof(newShape));
        var a = this;
        return Node((T[])Data.Clone(), (int[])newShape.Clone(), [a], o => { T[] g = o.Grad, ga = a.Grad; for (int i = 0; i < g.Length; i++) ga[i] += g[i]; });
    }

    /// <summary>Reorders the dimensions: dimension i of the result is dimension <c>axes[i]</c> of the input.</summary>
    public Tensor<T> Permute(params int[] axes)
    {
        if (axes.Length != Rank || axes.Distinct().Count() != Rank || axes.Any(x => x < 0 || x >= Rank))
            throw new ArgumentException("A permutation of the dimensions is expected.", nameof(axes));
        var newShape = axes.Select(x => shape[x]).ToArray();
        var stride = new int[Rank];
        for (int i = Rank - 1, s = 1; i >= 0; s *= shape[i], i--) stride[i] = s;
        var step = axes.Select(x => stride[x]).ToArray();
        var map = new int[Length];
        var index = new int[Rank];
        for (int n = 0, from = 0; n < map.Length; n++)
        {
            map[n] = from;
            for (int d = Rank - 1; d >= 0; d--)
            {
                from += step[d];
                if (++index[d] < newShape[d]) break;
                from -= step[d] * newShape[d];
                index[d] = 0;
            }
        }
        var y = new T[Length];
        for (int n = 0; n < y.Length; n++) y[n] = Data[map[n]];
        var a = this;
        return Node(y, newShape, [a], o => { T[] g = o.Grad, ga = a.Grad; for (int n = 0; n < g.Length; n++) ga[map[n]] += g[n]; });
    }

    // ---------- matrix product ----------

    /// <summary>
    /// The matrix product of the last two dimensions: [..., m, k] · [k, n] (one matrix for every batch) or [..., m, k] · [..., k, n] (one each).
    /// </summary>
    public Tensor<T> MatMul(Tensor<T> b)
    {
        if (Rank < 2 || b.Rank < 2) throw new ArgumentException("Both operands need at least two dimensions.");
        int m = shape[^2], k = shape[^1], n = b.shape[^1];
        if (b.shape[^2] != k) throw new ArgumentException($"Inner dimensions differ: {k} and {b.shape[^2]}.");
        bool shared = b.Rank == 2;
        if (!shared && !Shape[..^2].SequenceEqual(b.Shape[..^2])) throw new ArgumentException("The batch dimensions differ.");
        int batches = Length / (m * k);
        var newShape = (int[])shape.Clone();
        newShape[^1] = n;
        var y = new T[batches * m * n];
        // one large product over all the batch rows when the right matrix is shared
        if (shared && (long)batches * m * k * n >= 1 << 19) Products.MatMulParallel(Data, b.Data, y, batches * m, k, n);
        else
            for (int s = 0; s < batches; s++)
                Products.MatMul<T>(Data.AsSpan(s * m * k, m * k), b.Data.AsSpan(shared ? 0 : s * k * n, k * n), y.AsSpan(s * m * n, m * n), m, k, n);
        var a = this;
        return Node(y, newShape, [a, b], o =>
        {
            T[] g = o.Grad;
            for (int s = 0; s < batches; s++)
            {
                int ai = s * m * k, bi = shared ? 0 : s * k * n, ci = s * m * n;
                if (a.RequiresGrad)   // dA = dC · Bᵀ
                {
                    T[] ga = a.Grad;
                    for (int i = 0; i < m; i++)
                        for (int p = 0; p < k; p++)
                        {
                            T sum = T.Zero;
                            for (int j = 0; j < n; j++) sum += g[ci + i * n + j] * b.Data[bi + p * n + j];
                            ga[ai + i * k + p] += sum;
                        }
                }
                if (b.RequiresGrad)   // dB = Aᵀ · dC
                {
                    T[] gb = b.Grad;
                    for (int i = 0; i < m; i++)
                        for (int p = 0; p < k; p++)
                        {
                            T v = a.Data[ai + i * k + p];
                            for (int j = 0; j < n; j++) gb[bi + p * n + j] += v * g[ci + i * n + j];
                        }
                }
            }
        });
    }

    // ---------- softmax, losses, normalisation ----------

    /// <summary>
    /// Softmax over the last dimension, computed after subtracting the maximum so that it cannot overflow.
    /// With <paramref name="causal"/> the last two dimensions are a square table and position j &gt; i is excluded from row i.
    /// </summary>
    public Tensor<T> Softmax(bool causal = false)
    {
        int w = shape[^1];
        if (causal && (Rank < 2 || shape[^2] != w)) throw new ArgumentException("A causal softmax needs square last dimensions.");
        var y = new T[Length];
        for (int r = 0, row = 0; r < y.Length; r += w, row++)
        {
            int count = causal ? row % w + 1 : w;
            Softmax(Data.AsSpan(r, count), y.AsSpan(r, count));
            y.AsSpan(r + count, w - count).Fill(T.Zero);
        }
        var a = this;
        return Node(y, shape, [a], o =>
        {
            T[] g = o.Grad, ga = a.Grad;
            for (int r = 0; r < g.Length; r += w)
            {
                T dot = T.Zero;
                for (int j = 0; j < w; j++) dot += g[r + j] * o.Data[r + j];
                for (int j = 0; j < w; j++) ga[r + j] += o.Data[r + j] * (g[r + j] - dot);
            }
        });
    }

    static void Softmax(ReadOnlySpan<T> x, Span<T> y)
    {
        T max = x[0];
        foreach (T v in x) max = T.Max(max, v);
        T sum = T.Zero;
        for (int i = 0; i < x.Length; i++) { y[i] = T.Exp(x[i] - max); sum += y[i]; }
        for (int i = 0; i < x.Length; i++) y[i] /= sum;
    }

    /// <summary>log(softmax) over the last dimension, without taking the logarithm of a rounded probability.</summary>
    public Tensor<T> LogSoftmax()
    {
        int w = shape[^1];
        var y = new T[Length];
        for (int r = 0; r < y.Length; r += w)
        {
            T max = Data[r];
            for (int j = 1; j < w; j++) max = T.Max(max, Data[r + j]);
            T sum = T.Zero;
            for (int j = 0; j < w; j++) sum += T.Exp(Data[r + j] - max);
            T log = T.Log(sum);
            for (int j = 0; j < w; j++) y[r + j] = Data[r + j] - max - log;
        }
        var a = this;
        return Node(y, shape, [a], o =>
        {
            T[] g = o.Grad, ga = a.Grad;
            for (int r = 0; r < g.Length; r += w)
            {
                T total = T.Zero;
                for (int j = 0; j < w; j++) total += g[r + j];
                for (int j = 0; j < w; j++) ga[r + j] += g[r + j] - T.Exp(o.Data[r + j]) * total;
            }
        });
    }

    /// <summary>From a table [rows, columns] takes one element per row; the result has shape [rows].</summary>
    public Tensor<T> Pick(int[] columns)
    {
        if (Rank != 2 || columns.Length != shape[0]) throw new ArgumentException("One column index per row of a table is expected.", nameof(columns));
        int w = shape[1];
        var index = new int[columns.Length];
        var y = new T[columns.Length];
        for (int i = 0; i < y.Length; i++)
        {
            if ((uint)columns[i] >= (uint)w) throw new ArgumentOutOfRangeException(nameof(columns));
            index[i] = i * w + columns[i];
            y[i] = Data[index[i]];
        }
        var a = this;
        return Node(y, [y.Length], [a], o => { T[] g = o.Grad, ga = a.Grad; for (int i = 0; i < g.Length; i++) ga[index[i]] += g[i]; });
    }

    /// <summary>Mean cross-entropy of logits [rows, classes] against the index of the right class of each row.</summary>
    public Tensor<T> CrossEntropy(int[] targets) => LogSoftmax().Pick(targets).Mean().Scale(-T.One);

    /// <summary>The rows of a table [count, width] selected by index, in order: an embedding lookup.</summary>
    public Tensor<T> Rows(int[] indices)
    {
        if (Rank != 2 || indices.Length == 0) throw new ArgumentException("A table and at least one index are expected.");
        int w = shape[1];
        var y = new T[indices.Length * w];
        for (int i = 0; i < indices.Length; i++)
        {
            if ((uint)indices[i] >= (uint)shape[0]) throw new ArgumentOutOfRangeException(nameof(indices));
            Array.Copy(Data, indices[i] * w, y, i * w, w);
        }
        var kept = (int[])indices.Clone();
        var a = this;
        return Node(y, [indices.Length, w], [a], o =>
        {
            T[] g = o.Grad, ga = a.Grad;
            for (int i = 0; i < kept.Length; i++)
                for (int j = 0; j < w; j++) ga[kept[i] * w + j] += g[i * w + j];
        });
    }

    /// <summary>Layer normalisation over the last dimension (Ba, Kiros and Hinton, 2016): zero mean and unit variance, then a learned gain and bias.</summary>
    public Tensor<T> LayerNorm(Tensor<T> gain, Tensor<T> bias, double epsilon = 1e-5)
    {
        int w = shape[^1];
        if (gain.Length != w || bias.Length != w) throw new ArgumentException("Gain and bias need one element per feature.");
        T eps = C(epsilon), n = T.CreateChecked(w);
        var normal = new T[Length];
        var inverse = new T[Length / w];
        var y = new T[Length];
        for (int r = 0; r < y.Length; r += w)
        {
            T mean = T.Zero, variance = T.Zero;
            for (int j = 0; j < w; j++) mean += Data[r + j];
            mean /= n;
            for (int j = 0; j < w; j++) { T d = Data[r + j] - mean; variance += d * d; }
            T inv = inverse[r / w] = T.One / T.Sqrt(variance / n + eps);
            for (int j = 0; j < w; j++) { normal[r + j] = (Data[r + j] - mean) * inv; y[r + j] = normal[r + j] * gain.Data[j] + bias.Data[j]; }
        }
        var a = this;
        return Node(y, shape, [a, gain, bias], o =>
        {
            T[] g = o.Grad;
            var scaled = new T[w];
            for (int r = 0; r < g.Length; r += w)
            {
                for (int j = 0; j < w; j++)
                {
                    if (gain.RequiresGrad) gain.Grad[j] += g[r + j] * normal[r + j];
                    if (bias.RequiresGrad) bias.Grad[j] += g[r + j];
                    scaled[j] = g[r + j] * gain.Data[j];
                }
                if (!a.RequiresGrad) continue;
                T mean = T.Zero, dot = T.Zero;
                for (int j = 0; j < w; j++) { mean += scaled[j]; dot += scaled[j] * normal[r + j]; }
                mean /= n; dot /= n;
                T[] ga = a.Grad;
                for (int j = 0; j < w; j++) ga[r + j] += inverse[r / w] * (scaled[j] - mean - normal[r + j] * dot);
            }
        });
    }

    // ---------- images ----------

    /// <summary>
    /// Two-dimensional cross-correlation ("convolution" in neural networks) of images [batch, channels, height, width]
    /// with filters [outputs, channels, kernelHeight, kernelWidth] and one bias per output; zeros are added at the border.
    /// </summary>
    public Tensor<T> Conv2d(Tensor<T> filters, Tensor<T> bias, int stride = 1, int padding = 0)
    {
        if (Rank != 4 || filters.Rank != 4 || filters.shape[1] != shape[1]) throw new ArgumentException("Images [N,C,H,W] and filters [O,C,h,w] are expected.");
        ArgumentOutOfRangeException.ThrowIfLessThan(stride, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(padding);
        int n = shape[0], c = shape[1], h = shape[2], w = shape[3], outs = filters.shape[0], kh = filters.shape[2], kw = filters.shape[3];
        if (bias.Length != outs) throw new ArgumentException("One bias per filter is expected.", nameof(bias));
        if (h + 2 * padding < kh || w + 2 * padding < kw) throw new ArgumentException("The filter is larger than the padded image.");
        int oh = (h + 2 * padding - kh) / stride + 1, ow = (w + 2 * padding - kw) / stride + 1;
        var y = new T[n * outs * oh * ow];
        var a = this;

        // visits every (output element, input element, weight) triple once
        void Visit(Action<int, int, int> action)
        {
            for (int s = 0; s < n; s++)
                for (int o = 0; o < outs; o++)
                    for (int i = 0; i < oh; i++)
                        for (int j = 0; j < ow; j++)
                        {
                            int to = ((s * outs + o) * oh + i) * ow + j;
                            for (int ch = 0; ch < c; ch++)
                                for (int u = 0; u < kh; u++)
                                {
                                    int row = i * stride - padding + u;
                                    if (row < 0 || row >= h) continue;
                                    for (int v = 0; v < kw; v++)
                                    {
                                        int col = j * stride - padding + v;
                                        if (col >= 0 && col < w) action(to, ((s * c + ch) * h + row) * w + col, ((o * c + ch) * kh + u) * kw + v);
                                    }
                                }
                        }
        }

        for (int i = 0; i < y.Length; i++) y[i] = bias.Data[i / (oh * ow) % outs];
        Visit((to, from, k) => y[to] += a.Data[from] * filters.Data[k]);
        return Node(y, [n, outs, oh, ow], [a, filters, bias], node =>
        {
            T[] g = node.Grad;
            T[]? ga = a.RequiresGrad ? a.Grad : null, gf = filters.RequiresGrad ? filters.Grad : null;
            if (ga is not null || gf is not null)
                Visit((to, from, k) =>
                {
                    if (ga is not null) ga[from] += g[to] * filters.Data[k];
                    if (gf is not null) gf[k] += g[to] * a.Data[from];
                });
            if (bias.RequiresGrad) { var gb = bias.Grad; for (int i = 0; i < g.Length; i++) gb[i / (oh * ow) % outs] += g[i]; }
        });
    }

    /// <summary>The largest value of each non-overlapping size × size window of [batch, channels, height, width]; rows and columns that do not fill a window are dropped.</summary>
    public Tensor<T> MaxPool2d(int size)
    {
        if (Rank != 4 || size < 1 || shape[2] < size || shape[3] < size) throw new ArgumentException("Images [N,C,H,W] at least as large as the window are expected.");
        int h = shape[2], w = shape[3], oh = h / size, ow = w / size, planes = shape[0] * shape[1];
        var y = new T[planes * oh * ow];
        var from = new int[y.Length];
        for (int p = 0; p < planes; p++)
            for (int i = 0; i < oh; i++)
                for (int j = 0; j < ow; j++)
                {
                    int to = (p * oh + i) * ow + j, best = (p * h + i * size) * w + j * size;
                    for (int u = 0; u < size; u++)
                        for (int v = 0; v < size; v++)
                        {
                            int k = (p * h + i * size + u) * w + j * size + v;
                            if (Data[k] > Data[best]) best = k;
                        }
                    y[to] = Data[best];
                    from[to] = best;
                }
        var a = this;
        return Node(y, [shape[0], shape[1], oh, ow], [a], o => { T[] g = o.Grad, ga = a.Grad; for (int i = 0; i < g.Length; i++) ga[from[i]] += g[i]; });
    }
}
