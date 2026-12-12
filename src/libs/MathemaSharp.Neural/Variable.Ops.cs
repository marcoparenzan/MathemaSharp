// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using MathemaSharp.Arrays;

namespace MathemaSharp.Neural;

public sealed partial class Variable<T>
{
    static T C(double v) => T.CreateChecked(v);

    // ---------- element by element ----------

    public Variable<T> Add(Variable<T> b) => Node(Value + b.Value, [this, b], o =>
    {
        Accumulate(o.Grad);
        b.Accumulate(o.Grad);
    });

    public Variable<T> Subtract(Variable<T> b) => Node(Value - b.Value, [this, b], o =>
    {
        Accumulate(o.Grad);
        if (b.RequiresGrad) b.Accumulate(-o.Grad);
    });

    public Variable<T> Multiply(Variable<T> b) => Node(Value * b.Value, [this, b], o =>
    {
        if (Value.Shape.SequenceEqual(b.Value.Shape))   // no temporary arrays in the common case
        {
            T[] g = o.Grad.Buffer, x = Data, y = b.Data;
            if (RequiresGrad) { T[] ga = Grad.Buffer; for (int i = 0; i < g.Length; i++) ga[i] += g[i] * y[i]; }
            if (b.RequiresGrad) { T[] gb = b.Grad.Buffer; for (int i = 0; i < g.Length; i++) gb[i] += g[i] * x[i]; }
            return;
        }
        if (RequiresGrad) Accumulate(o.Grad * b.Value);
        if (b.RequiresGrad) b.Accumulate(o.Grad * Value);
    });

    public static Variable<T> operator +(Variable<T> a, Variable<T> b) => a.Add(b);
    public static Variable<T> operator -(Variable<T> a, Variable<T> b) => a.Subtract(b);
    public static Variable<T> operator *(Variable<T> a, Variable<T> b) => a.Multiply(b);

    /// <summary>Applies f to every element; <paramref name="df"/> receives the input and the output.</summary>
    Variable<T> Map(Func<T, T> f, Func<T, T, T> df)
    {
        var x = Data;
        var y = new T[x.Length];
        for (int i = 0; i < y.Length; i++) y[i] = f(x[i]);
        var a = this;
        return Node(y, Value.Shape.ToArray(), [a], o =>
        {
            T[] g = o.Grad.Buffer, ga = a.Grad.Buffer;
            for (int i = 0; i < g.Length; i++) ga[i] += g[i] * df(x[i], y[i]);
        });
    }

    public Variable<T> Scale(T factor) => Map(x => x * factor, (_, _) => factor);
    public Variable<T> Relu() => Map(static x => T.Max(x, T.Zero), static (x, _) => x > T.Zero ? T.One : T.Zero);
    public Variable<T> Tanh() => Map(static x => T.Tanh(x), static (_, y) => T.One - y * y);
    public Variable<T> Sigmoid() => Map(static x => T.One / (T.One + T.Exp(-x)), static (_, y) => y * (T.One - y));
    public Variable<T> Exp() => Map(static x => T.Exp(x), static (_, y) => y);
    public Variable<T> Log() => Map(static x => T.Log(x), static (x, _) => T.One / x);
    public Variable<T> Square() => Map(static x => x * x, static (x, _) => x + x);

    /// <summary>The Gaussian error linear unit in its tanh form (Hendrycks and Gimpel, 2016).</summary>
    public Variable<T> Gelu()
    {
        T half = C(0.5), k = T.Sqrt(C(2) / T.Pi), c = C(0.044715);   // 0.044715: the published constant
        return Map(x => half * x * (T.One + T.Tanh(k * (x + c * x * x * x))), (x, _) =>
        {
            T t = T.Tanh(k * (x + c * x * x * x));
            return half * (T.One + t) + half * x * (T.One - t * t) * k * (T.One + C(3) * c * x * x);
        });
    }

    // ---------- reductions and shapes ----------

    /// <summary>The sum of all the elements, of rank zero.</summary>
    public Variable<T> Sum() => Reduce(T.One);
    public Variable<T> Mean() => Reduce(T.One / T.CreateChecked(Size));

    Variable<T> Reduce(T weight)
    {
        T s = Value.Sum(method: MathemaSharp.Kernels.SumMethod.Sequential).Item;
        var a = this;
        return Node(NDArray<T>.Scalar(s * weight), [a], o =>
        {
            T g = o.Grad.Buffer[0] * weight;
            T[] ga = a.Grad.Buffer;
            for (int i = 0; i < ga.Length; i++) ga[i] += g;
        });
    }

    /// <summary>Mean of the squared differences from a target of the same shape.</summary>
    public Variable<T> MeanSquaredError(Variable<T> target)
    {
        if (!Shape.SequenceEqual(target.Shape)) throw new ArgumentException("The target must have the same shape.", nameof(target));
        return Subtract(target).Square().Mean();
    }

    public Variable<T> Reshape(params int[] newShape)
    {
        var a = this;
        return Node(Value.Reshape(newShape), [a], o => a.Accumulate(o.Grad.Reshape(a.Value.Shape)));
    }

    /// <summary>Reorders the dimensions: dimension i of the result is dimension <c>axes[i]</c> of the input.</summary>
    public Variable<T> Permute(params int[] axes)
    {
        var permuted = Value.Transpose(axes);
        var back = new int[axes.Length];
        for (int i = 0; i < axes.Length; i++) back[(axes[i] + axes.Length) % axes.Length] = i;
        var a = this;
        return Node(permuted.Copy(), [a], o => a.Accumulate(o.Grad.Transpose(back)));
    }

    // ---------- matrix product ----------

    /// <summary>
    /// The matrix product of the last two dimensions, [..., m, k] · [..., k, n]; the leading dimensions broadcast.
    /// </summary>
    public Variable<T> MatMul(Variable<T> b)
    {
        if (Rank < 2 || b.Rank < 2) throw new ArgumentException("Both operands need at least two dimensions.");
        var a = this;
        return Node(Value.MatMul(b.Value), [a, b], o =>
        {
            // dA = dC · Bᵀ and dB = Aᵀ · dC, added into the gradient itself when that can be done without temporary arrays
            if (a.RequiresGrad && !a.AddToLeftFactor(o.Grad, b)) a.Accumulate(o.Grad.MatMul(b.Value.SwapAxes(-1, -2)));
            if (b.RequiresGrad && !b.AddToRightFactor(o.Grad, a)) b.Accumulate(a.Value.SwapAxes(-1, -2).MatMul(o.Grad));
        });
    }

    // Above this number of multiplications the general route is taken: it shares the product among threads, and its temporaries no longer matter.
    const long InPlaceProduct = 1 << 19;

    // This is the left operand [..., m, k] of a product whose gradient is dc [..., m, n]. No, when the gradient has to be summed over broadcast axes.
    bool AddToLeftFactor(NDArray<T> dc, Variable<T> right)
    {
        int m = Shape[^2], k = Shape[^1], n = right.Shape[^1];
        var batch = dc.Shape[..^2];
        bool shared = right.Size == k * n;
        if ((long)m * k * n >= InPlaceProduct || !Shape[..^2].SequenceEqual(batch) || !(shared || right.Shape[..^2].SequenceEqual(batch))) return false;
        T[] g = dc.Buffer, grad = Grad.Buffer, y = right.Data;
        for (int s = 0; s < Size / (m * k); s++)
            Kernels.Products.AddMatMulTransposedRight<T>(g.AsSpan(s * m * n, m * n), y.AsSpan(shared ? 0 : s * k * n, k * n), grad.AsSpan(s * m * k, m * k), m, n, k);
        return true;
    }

    // This is the right operand [..., k, n]. One matrix shared by all the batches of the left operand takes all their rows at once.
    bool AddToRightFactor(NDArray<T> dc, Variable<T> left)
    {
        int k = Shape[^2], n = Shape[^1], m = left.Shape[^2];
        var batch = dc.Shape[..^2];
        bool shared = Size == k * n, leftShared = left.Size == m * k;
        if (!(leftShared || left.Shape[..^2].SequenceEqual(batch))) return false;
        int batches = dc.Size / (m * n);
        if (shared && !leftShared) { m *= batches; batches = 1; }
        else if (!(Shape[..^2].SequenceEqual(batch) || (shared && batches == 1))) return false;
        if ((long)m * k * n >= InPlaceProduct) return false;
        T[] g = dc.Buffer, grad = Grad.Buffer, x = left.Data;
        for (int s = 0; s < batches; s++)
            Kernels.Products.AddMatMulTransposedLeft<T>(x.AsSpan(leftShared ? 0 : s * m * k, m * k), g.AsSpan(s * m * n, m * n), grad.AsSpan(s * k * n, k * n), m, k, n);
        return true;
    }

    // ---------- softmax, losses, normalisation ----------

    /// <summary>
    /// Softmax over the last dimension, computed after subtracting the maximum so that it cannot overflow.
    /// With <paramref name="causal"/> the last two dimensions are a square table and position j &gt; i is excluded from row i.
    /// </summary>
    public Variable<T> Softmax(bool causal = false)
    {
        int w = Shape[^1];
        if (causal && (Rank < 2 || Shape[^2] != w)) throw new ArgumentException("A causal softmax needs square last dimensions.");
        var y = new T[Size];
        for (int r = 0, row = 0; r < y.Length; r += w, row++)
        {
            int count = causal ? row % w + 1 : w;
            Softmax(Data.AsSpan(r, count), y.AsSpan(r, count));
            y.AsSpan(r + count, w - count).Fill(T.Zero);
        }
        var a = this;
        return Node(y, Value.Shape.ToArray(), [a], o =>
        {
            T[] g = o.Grad.Buffer, ga = a.Grad.Buffer;
            for (int r = 0; r < g.Length; r += w)
            {
                T dot = T.Zero;
                for (int j = 0; j < w; j++) dot += g[r + j] * o.Value.Buffer[r + j];
                for (int j = 0; j < w; j++) ga[r + j] += o.Value.Buffer[r + j] * (g[r + j] - dot);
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
    public Variable<T> LogSoftmax()
    {
        int w = Shape[^1];
        var y = new T[Size];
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
        return Node(y, Value.Shape.ToArray(), [a], o =>
        {
            T[] g = o.Grad.Buffer, ga = a.Grad.Buffer;
            for (int r = 0; r < g.Length; r += w)
            {
                T total = T.Zero;
                for (int j = 0; j < w; j++) total += g[r + j];
                for (int j = 0; j < w; j++) ga[r + j] += g[r + j] - T.Exp(o.Value.Buffer[r + j]) * total;
            }
        });
    }

    /// <summary>From a table [rows, columns] takes one element per row; the result has shape [rows].</summary>
    public Variable<T> Pick(int[] columns)
    {
        if (Rank != 2 || columns.Length != Shape[0]) throw new ArgumentException("One column index per row of a table is expected.", nameof(columns));
        int w = Shape[1];
        var index = new int[columns.Length];
        var y = new T[columns.Length];
        for (int i = 0; i < y.Length; i++)
        {
            if ((uint)columns[i] >= (uint)w) throw new ArgumentOutOfRangeException(nameof(columns));
            index[i] = i * w + columns[i];
            y[i] = Data[index[i]];
        }
        var a = this;
        return Node(y, [y.Length], [a], o => { T[] g = o.Grad.Buffer, ga = a.Grad.Buffer; for (int i = 0; i < g.Length; i++) ga[index[i]] += g[i]; });
    }

    /// <summary>Mean cross-entropy of logits [rows, classes] against the index of the right class of each row.</summary>
    public Variable<T> CrossEntropy(int[] targets) => LogSoftmax().Pick(targets).Mean().Scale(-T.One);

    /// <summary>The rows of a table [count, width] selected by index, in order: an embedding lookup.</summary>
    public Variable<T> Rows(int[] indices)
    {
        if (Rank != 2 || indices.Length == 0) throw new ArgumentException("A table and at least one index are expected.");
        int w = Shape[1];
        var y = new T[indices.Length * w];
        for (int i = 0; i < indices.Length; i++)
        {
            if ((uint)indices[i] >= (uint)Shape[0]) throw new ArgumentOutOfRangeException(nameof(indices));
            Array.Copy(Data, indices[i] * w, y, i * w, w);
        }
        var kept = (int[])indices.Clone();
        var a = this;
        return Node(y, [indices.Length, w], [a], o =>
        {
            T[] g = o.Grad.Buffer, ga = a.Grad.Buffer;
            for (int i = 0; i < kept.Length; i++)
                for (int j = 0; j < w; j++) ga[kept[i] * w + j] += g[i * w + j];
        });
    }

    /// <summary>Layer normalisation over the last dimension (Ba, Kiros and Hinton, 2016): zero mean and unit variance, then a learned gain and bias.</summary>
    public Variable<T> LayerNorm(Variable<T> gain, Variable<T> bias) => LayerNorm(gain, bias, C(1e-5));

    public Variable<T> LayerNorm(Variable<T> gain, Variable<T> bias, T epsilon)
    {
        int w = Shape[^1];
        if (gain.Size != w || bias.Size != w) throw new ArgumentException("Gain and bias need one element per feature.");
        T eps = epsilon, n = T.CreateChecked(w);
        var normal = new T[Size];
        var inverse = new T[Size / w];
        var y = new T[Size];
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
        return Node(y, Value.Shape.ToArray(), [a, gain, bias], o =>
        {
            T[] g = o.Grad.Buffer;
            var scaled = new T[w];
            for (int r = 0; r < g.Length; r += w)
            {
                for (int j = 0; j < w; j++)
                {
                    if (gain.RequiresGrad) gain.Grad.Buffer[j] += g[r + j] * normal[r + j];
                    if (bias.RequiresGrad) bias.Grad.Buffer[j] += g[r + j];
                    scaled[j] = g[r + j] * gain.Data[j];
                }
                if (!a.RequiresGrad) continue;
                T mean = T.Zero, dot = T.Zero;
                for (int j = 0; j < w; j++) { mean += scaled[j]; dot += scaled[j] * normal[r + j]; }
                mean /= n; dot /= n;
                T[] ga = a.Grad.Buffer;
                for (int j = 0; j < w; j++) ga[r + j] += inverse[r / w] * (scaled[j] - mean - normal[r + j] * dot);
            }
        });
    }

    // ---------- images ----------

    /// <summary>
    /// Two-dimensional cross-correlation ("convolution" in neural networks) of images [batch, channels, height, width]
    /// with filters [outputs, channels, kernelHeight, kernelWidth] and one bias per output; zeros are added at the border.
    /// </summary>
    public Variable<T> Conv2d(Variable<T> filters, Variable<T> bias, int stride = 1, int padding = 0)
    {
        if (Rank != 4 || filters.Rank != 4 || filters.Shape[1] != Shape[1]) throw new ArgumentException("Images [N,C,H,W] and filters [O,C,h,w] are expected.");
        ArgumentOutOfRangeException.ThrowIfLessThan(stride, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(padding);
        int n = Shape[0], c = Shape[1], h = Shape[2], w = Shape[3], outs = filters.Shape[0], kh = filters.Shape[2], kw = filters.Shape[3];
        if (bias.Size != outs) throw new ArgumentException("One bias per filter is expected.", nameof(bias));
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
            T[] g = node.Grad.Buffer;
            T[]? ga = a.RequiresGrad ? a.Grad.Buffer : null, gf = filters.RequiresGrad ? filters.Grad.Buffer : null;
            if (ga is not null || gf is not null)
                Visit((to, from, k) =>
                {
                    if (ga is not null) ga[from] += g[to] * filters.Data[k];
                    if (gf is not null) gf[k] += g[to] * a.Data[from];
                });
            if (bias.RequiresGrad) { var gb = bias.Grad.Buffer; for (int i = 0; i < g.Length; i++) gb[i / (oh * ow) % outs] += g[i]; }
        });
    }

    /// <summary>The largest value of each non-overlapping size × size window of [batch, channels, height, width]; rows and columns that do not fill a window are dropped.</summary>
    public Variable<T> MaxPool2d(int size)
    {
        if (Rank != 4 || size < 1 || Shape[2] < size || Shape[3] < size) throw new ArgumentException("Images [N,C,H,W] at least as large as the window are expected.");
        int h = Shape[2], w = Shape[3], oh = h / size, ow = w / size, planes = Shape[0] * Shape[1];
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
        return Node(y, [Shape[0], Shape[1], oh, ow], [a], o => { T[] g = o.Grad.Buffer, ga = a.Grad.Buffer; for (int i = 0; i < g.Length; i++) ga[from[i]] += g[i]; });
    }
}
