// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;
using MathemaSharp.Arrays;

namespace MathemaSharp.Neural;

/// <summary>
/// An array (<see cref="Value"/>) that remembers how it was computed, so that <see cref="Backward"/> can apply the chain rule from a
/// scalar result back to every input that asked for a gradient (reverse-mode automatic differentiation, "backpropagation").
/// The values of a variable are one contiguous row-major array that fills its buffer.
/// </summary>
public sealed partial class Variable<T> where T : IFloatingPointIeee754<T>
{
    readonly Variable<T>[] parents;
    Action<Variable<T>>? backward;
    NDArray<T>? grad;

    Variable(NDArray<T> value, bool requiresGrad, Variable<T>[]? parents = null)
    {
        Value = value; RequiresGrad = requiresGrad; this.parents = parents ?? [];
    }

    /// <summary>The array. Optimisers change its elements in place.</summary>
    public NDArray<T> Value { get; }

    public ReadOnlySpan<int> Shape => Value.Shape;
    public int Rank => Value.Rank;
    public int Size => Value.Size;

    // The elements of the value: by the invariant of the class, the whole buffer in row-major order.
    T[] Data => Value.Buffer;

    /// <summary>True for a parameter and for everything computed from one.</summary>
    public bool RequiresGrad { get; }

    /// <summary>dL/dthis, filled by <see cref="Backward"/> and accumulated until <see cref="ZeroGrad"/>. Same shape as <see cref="Value"/>.</summary>
    public NDArray<T> Grad => grad ??= NDArray<T>.Zeros(Value.Shape);

    public void ZeroGrad() => grad?.AsSpan().Fill(T.Zero);

    /// <summary>The single element of a variable with one element.</summary>
    public T Item => Value.Item;

    /// <summary>An input or constant. A contiguous array that fills its buffer is used as it is, any other is copied.</summary>
    public static Variable<T> From(NDArray<T> value) => Leaf(value, false);

    /// <summary>As <see cref="From(NDArray{T})"/> over a CLR array, which is used and not copied.</summary>
    public static Variable<T> From(T[] data, params int[] shape) => Leaf(NDArray<T>.Wrap(data, shape), false);

    /// <summary>A leaf whose gradient is wanted.</summary>
    public static Variable<T> Parameter(NDArray<T> value) => Leaf(value, true);

    public static Variable<T> Parameter(T[] data, params int[] shape) => Leaf(NDArray<T>.Wrap(data, shape), true);

    static Variable<T> Leaf(NDArray<T> value, bool requiresGrad)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Rank == 0 || value.Size == 0) throw new ArgumentException("At least one dimension, and no empty one, is required.", nameof(value));
        return new(Whole(value), requiresGrad);
    }

    // The invariant of the values: contiguous, from the start of the buffer to its end.
    static NDArray<T> Whole(NDArray<T> a) => a.IsContiguous && a.Offset == 0 && a.Size == a.Buffer.Length ? a : a.Copy();

    /// <summary>The result of an operation: it keeps the backward rule only when some input needs a gradient.</summary>
    static Variable<T> Node(NDArray<T> value, Variable<T>[] parents, Action<Variable<T>> backward)
    {
        bool needs = parents.Any(p => p.RequiresGrad);
        var v = new Variable<T>(Whole(value), needs, needs ? parents : null);
        if (needs) v.backward = backward;
        return v;
    }

    static Variable<T> Node(T[] data, int[] shape, Variable<T>[] parents, Action<Variable<T>> backward)
        => Node(NDArray<T>.Wrap(data, shape), parents, backward);

    /// <summary>Adds a contribution to the gradient; one of a broadcast shape is first summed back to the shape of the value.</summary>
    void Accumulate(NDArray<T> contribution)
    {
        if (RequiresGrad) Elementwise.Update<T, T, AddOperator<T>>(Grad, contribution.SumTo(Value.Shape));
    }

    /// <summary>Computes the gradients of this scalar with respect to all the parameters it depends on.</summary>
    public void Backward()
    {
        if (Size != 1) throw new InvalidOperationException("Backward starts from a single number.");
        if (!RequiresGrad) throw new InvalidOperationException("The result does not depend on any parameter.");
        // depth-first order without recursion: long chains must not overflow the stack
        var order = new List<Variable<T>>();
        var seen = new HashSet<Variable<T>>(ReferenceEqualityComparer.Instance);
        var stack = new Stack<(Variable<T> Node, int Next)>();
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
        Grad.Buffer[0] += T.One;
        for (int i = order.Count - 1; i >= 0; i--) order[i].backward?.Invoke(order[i]);
    }

    /// <summary>A copy of the values without history.</summary>
    public Variable<T> Detach() => new(Value.Copy(), false);
}
