// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;

namespace MathemaSharp.Neural;

/// <summary>
/// A dense row-major array that remembers how it was computed, so that <see cref="Backward"/> can apply the chain rule
/// from a scalar result back to every input that asked for a gradient (reverse-mode automatic differentiation, "backpropagation").
/// </summary>
public sealed partial class Tensor<T> where T : IFloatingPointIeee754<T>
{
    readonly int[] shape;
    readonly Tensor<T>[] parents;
    Action<Tensor<T>>? backward;
    T[]? grad;

    Tensor(T[] data, int[] shape, bool requiresGrad, Tensor<T>[]? parents = null)
    {
        Data = data; this.shape = shape; RequiresGrad = requiresGrad; this.parents = parents ?? [];
    }

    /// <summary>The elements, row-major. Optimisers change them in place.</summary>
    public T[] Data { get; }

    public ReadOnlySpan<int> Shape => shape;
    public int Rank => shape.Length;
    public int Length => Data.Length;

    /// <summary>True for a parameter and for everything computed from one.</summary>
    public bool RequiresGrad { get; }

    /// <summary>dL/dthis, filled by <see cref="Backward"/> and accumulated until <see cref="ZeroGrad"/>.</summary>
    public T[] Grad => grad ??= Filled(Data.Length, T.Zero);

    public void ZeroGrad() { if (grad is not null) Array.Fill(grad, T.Zero); }

    /// <summary>The single element of a tensor of length 1.</summary>
    public T Item => Data.Length == 1 ? Data[0] : throw new InvalidOperationException("The tensor has more than one element.");

    /// <summary>An input or constant. The array is used as it is, not copied.</summary>
    public static Tensor<T> From(T[] data, params int[] shape) => Leaf(data, shape, false);

    /// <summary>A leaf whose gradient is wanted.</summary>
    public static Tensor<T> Parameter(T[] data, params int[] shape) => Leaf(data, shape, true);

    static Tensor<T> Leaf(T[] data, int[] shape, bool requiresGrad)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (shape.Length == 0) throw new ArgumentException("At least one dimension is required.", nameof(shape));
        long n = 1;
        foreach (int d in shape) { ArgumentOutOfRangeException.ThrowIfLessThan(d, 1, nameof(shape)); n *= d; }
        if (n != data.Length) throw new ArgumentException($"The shape needs {n} elements, the array has {data.Length}.", nameof(shape));
        return new(data, (int[])shape.Clone(), requiresGrad);
    }

    static T[] Filled(int n, T value) { var a = new T[n]; Array.Fill(a, value); return a; }

    /// <summary>The result of an operation: it keeps the backward rule only when some input needs a gradient.</summary>
    static Tensor<T> Node(T[] data, int[] shape, Tensor<T>[] parents, Action<Tensor<T>> backward)
    {
        bool needs = parents.Any(p => p.RequiresGrad);
        var t = new Tensor<T>(data, shape, needs, needs ? parents : null);
        if (needs) t.backward = backward;
        return t;
    }

    /// <summary>Computes the gradients of this scalar with respect to all the parameters it depends on.</summary>
    public void Backward()
    {
        if (Data.Length != 1) throw new InvalidOperationException("Backward starts from a scalar (length 1).");
        if (!RequiresGrad) throw new InvalidOperationException("The result does not depend on any parameter.");
        // depth-first order without recursion: long chains must not overflow the stack
        var order = new List<Tensor<T>>();
        var seen = new HashSet<Tensor<T>>(ReferenceEqualityComparer.Instance);
        var stack = new Stack<(Tensor<T> Node, int Next)>();
        stack.Push((this, 0));
        seen.Add(this);
        while (stack.Count > 0)
        {
            var (node, next) = stack.Pop();
            if (next < node.parents.Length)
            {
                stack.Push((node, next + 1));
                var p = node.parents[next];
                if (p.RequiresGrad && seen.Add(p)) stack.Push((p, 0));
            }
            else order.Add(node);
        }
        foreach (var node in order) if (node.parents.Length > 0) node.ZeroGrad();   // intermediate gradients belong to one pass
        Grad[0] += T.One;
        for (int i = order.Count - 1; i >= 0; i--) order[i].backward?.Invoke(order[i]);
    }

    /// <summary>A copy of the values without history.</summary>
    public Tensor<T> Detach() => new((T[])Data.Clone(), (int[])shape.Clone(), false);
}
