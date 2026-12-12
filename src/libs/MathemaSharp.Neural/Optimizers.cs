// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;

namespace MathemaSharp.Neural;

/// <summary>Moves the parameters against their gradients. Call <see cref="ZeroGrad"/>, run the model, call <c>Backward</c>, then <see cref="Step"/>.</summary>
public abstract class Optimizer<T> where T : IFloatingPointIeee754<T>
{
    protected readonly Variable<T>[] Parameters;

    private protected Optimizer(IEnumerable<Variable<T>> parameters)
    {
        Parameters = parameters.ToArray();
        if (Parameters.Length == 0 || Parameters.Any(p => !p.RequiresGrad)) throw new ArgumentException("Parameters that require a gradient are expected.", nameof(parameters));
    }

    public void ZeroGrad() { foreach (var p in Parameters) p.ZeroGrad(); }

    public abstract void Step();
}

/// <summary>Gradient descent with optional momentum: v ← μv + g, w ← w − ηv.</summary>
public sealed class Sgd<T> : Optimizer<T> where T : IFloatingPointIeee754<T>
{
    readonly T rate;
    readonly T[][] velocity;

    public Sgd(IEnumerable<Variable<T>> parameters, T rate) : base(parameters)
    {
        this.rate = rate;
        velocity = Parameters.Select(p => Enumerable.Repeat(T.Zero, p.Size).ToArray()).ToArray();
    }

    /// <summary>μ, the share of the previous step that is kept.</summary>
    public T Momentum { get; init; } = T.Zero;

    public override void Step()
    {
        for (int n = 0; n < Parameters.Length; n++)
        {
            Span<T> w = Parameters[n].Value.AsSpan(), g = Parameters[n].Grad.AsSpan(), v = velocity[n];
            for (int i = 0; i < w.Length; i++) { v[i] = Momentum * v[i] + g[i]; w[i] -= rate * v[i]; }
        }
    }
}

/// <summary>Adam (Kingma and Ba, 2015) with bias correction: each parameter gets a step adapted to the history of its gradient.</summary>
public sealed class Adam<T> : Optimizer<T> where T : IFloatingPointIeee754<T>
{
    readonly T[][] mean, square;
    T power1 = T.One, power2 = T.One;

    public Adam(IEnumerable<Variable<T>> parameters) : base(parameters)
    {
        mean = Parameters.Select(p => Enumerable.Repeat(T.Zero, p.Size).ToArray()).ToArray();
        square = Parameters.Select(p => Enumerable.Repeat(T.Zero, p.Size).ToArray()).ToArray();
    }

    public T Rate { get; init; } = T.CreateChecked(1e-3);
    public T Beta1 { get; init; } = T.CreateChecked(0.9);
    public T Beta2 { get; init; } = T.CreateChecked(0.999);
    public T Epsilon { get; init; } = T.CreateChecked(1e-8);

    public override void Step()
    {
        T rate = Rate, beta1 = Beta1, beta2 = Beta2, epsilon = Epsilon;
        power1 *= beta1;
        power2 *= beta2;
        for (int n = 0; n < Parameters.Length; n++)
        {
            Span<T> w = Parameters[n].Value.AsSpan(), g = Parameters[n].Grad.AsSpan(), m = mean[n], s = square[n];
            for (int i = 0; i < w.Length; i++)
            {
                m[i] = beta1 * m[i] + (T.One - beta1) * g[i];
                s[i] = beta2 * s[i] + (T.One - beta2) * g[i] * g[i];
                w[i] -= rate * (m[i] / (T.One - power1)) / (T.Sqrt(s[i] / (T.One - power2)) + epsilon);
            }
        }
    }
}
