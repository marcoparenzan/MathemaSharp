// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;

namespace MathemaSharp.Neural;

/// <summary>Moves the parameters against their gradients. Call <see cref="ZeroGrad"/>, run the model, call <c>Backward</c>, then <see cref="Step"/>.</summary>
public abstract class Optimizer<T> where T : IFloatingPointIeee754<T>
{
    protected readonly Tensor<T>[] Parameters;

    private protected Optimizer(IEnumerable<Tensor<T>> parameters)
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
    readonly T rate, momentum;
    readonly T[][] velocity;

    public Sgd(IEnumerable<Tensor<T>> parameters, T rate, T? momentum = default) : base(parameters)
    {
        this.rate = rate;
        this.momentum = momentum ?? T.Zero;
        velocity = Parameters.Select(p => Enumerable.Repeat(T.Zero, p.Length).ToArray()).ToArray();
    }

    public override void Step()
    {
        for (int n = 0; n < Parameters.Length; n++)
        {
            T[] w = Parameters[n].Data, g = Parameters[n].Grad, v = velocity[n];
            for (int i = 0; i < w.Length; i++) { v[i] = momentum * v[i] + g[i]; w[i] -= rate * v[i]; }
        }
    }
}

/// <summary>Adam (Kingma and Ba, 2015) with bias correction: each parameter gets a step adapted to the history of its gradient.</summary>
public sealed class Adam<T> : Optimizer<T> where T : IFloatingPointIeee754<T>
{
    readonly T rate, beta1, beta2, epsilon;
    readonly T[][] mean, square;
    T power1 = T.One, power2 = T.One;

    public Adam(IEnumerable<Tensor<T>> parameters, double rate = 1e-3, double beta1 = 0.9, double beta2 = 0.999, double epsilon = 1e-8) : base(parameters)
    {
        this.rate = T.CreateChecked(rate); this.beta1 = T.CreateChecked(beta1); this.beta2 = T.CreateChecked(beta2); this.epsilon = T.CreateChecked(epsilon);
        mean = Parameters.Select(p => Enumerable.Repeat(T.Zero, p.Length).ToArray()).ToArray();
        square = Parameters.Select(p => Enumerable.Repeat(T.Zero, p.Length).ToArray()).ToArray();
    }

    public override void Step()
    {
        power1 *= beta1;
        power2 *= beta2;
        for (int n = 0; n < Parameters.Length; n++)
        {
            T[] w = Parameters[n].Data, g = Parameters[n].Grad, m = mean[n], s = square[n];
            for (int i = 0; i < w.Length; i++)
            {
                m[i] = beta1 * m[i] + (T.One - beta1) * g[i];
                s[i] = beta2 * s[i] + (T.One - beta2) * g[i] * g[i];
                w[i] -= rate * (m[i] / (T.One - power1)) / (T.Sqrt(s[i] / (T.One - power2)) + epsilon);
            }
        }
    }
}
