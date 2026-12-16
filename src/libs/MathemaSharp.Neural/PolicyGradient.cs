// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;

namespace MathemaSharp.Neural;

/// <summary>A task where an agent observes numbers, chooses one of a few actions and receives a reward, until the episode ends.</summary>
public interface IEnvironment<T> where T : IFloatingPointIeee754<T>
{
    int Observations { get; }
    int Actions { get; }
    /// <summary>Starts an episode and returns the first observation.</summary>
    T[] Reset(Random random);
    (T[] Observation, T Reward, bool Done) Step(int action);
}

/// <summary>
/// The pole on a cart (Barto, Sutton and Anderson, 1983) with the constants of the common benchmark: push left or right to keep the pole up;
/// reward 1 per step, at most <see cref="MaxSteps"/>. The episode ends when the pole leans more than 12° or the cart leaves ±2.4.
/// </summary>
public sealed class CartPole<T> : IEnvironment<T> where T : IFloatingPointIeee754<T>
{
    public const int MaxSteps = 500;
    static readonly T Gravity = T.CreateChecked(9.8), Cart = T.One, Pole = T.CreateChecked(0.1), Half = T.CreateChecked(0.5),
        Force = T.CreateChecked(10), Dt = T.CreateChecked(0.02), FourThirds = T.CreateChecked(4) / T.CreateChecked(3),
        Edge = T.CreateChecked(2.4), Lean = T.CreateChecked(12) * T.Pi / T.CreateChecked(180);
    T x = T.Zero, v = T.Zero, angle = T.Zero, spin = T.Zero;
    int steps;

    public int Observations => 4;
    public int Actions => 2;

    public T[] Reset(Random random)
    {
        T width = T.CreateChecked(0.1), low = T.CreateChecked(0.05);
        T Small() => T.CreateChecked(random.NextDouble()) * width - low;
        (x, v, angle, spin, steps) = (Small(), Small(), Small(), Small(), 0);
        return [x, v, angle, spin];
    }

    public (T[] Observation, T Reward, bool Done) Step(int action)
    {
        T f = action == 1 ? Force : -Force, sin = T.Sin(angle), cos = T.Cos(angle);
        T temp = (f + Pole * Half * spin * spin * sin) / (Cart + Pole);
        T angular = (Gravity * sin - cos * temp) / (Half * (FourThirds - Pole * cos * cos / (Cart + Pole)));
        T linear = temp - Pole * Half * angular * cos / (Cart + Pole);
        x += Dt * v; v += Dt * linear; angle += Dt * spin; spin += Dt * angular;
        steps++;
        bool done = T.Abs(x) > Edge || T.Abs(angle) > Lean || steps >= MaxSteps;
        return ([x, v, angle, spin], T.One, done);
    }
}

/// <summary>What a <see cref="PolicyGradient{T}"/> learns from and how fast.</summary>
public sealed record PolicyGradientOptions<T>(int Observations, int Actions, int Hidden = 32, int Seed = 0) where T : IFloatingPointIeee754<T>
{
    public T LearningRate { get; init; } = T.CreateChecked(0.01);
    /// <summary>The weight of a reward one step later, in (0, 1].</summary>
    public T Discount { get; init; } = T.CreateChecked(0.99);
}

/// <summary>
/// REINFORCE (Williams, 1992) with a normalised baseline: play some episodes, then make more likely the actions that were followed
/// by more discounted reward than usual. The policy is a perceptron whose outputs are the logits of the actions.
/// </summary>
public sealed partial class PolicyGradient<T> : IModule<T> where T : IFloatingPointIeee754<T>
{
    readonly Perceptron<T> policy;
    readonly Adam<T> optimizer;
    readonly Random random;
    readonly PolicyGradientOptions<T> options;

    public PolicyGradient(PolicyGradientOptions<T> options)
    {
        if (!(options.Discount > T.Zero && options.Discount <= T.One)) throw new ArgumentOutOfRangeException(nameof(options), "The discount is in (0, 1].");
        this.options = options;
        random = new Random(options.Seed);
        policy = new(new Random(options.Seed + 1), options.Observations, options.Hidden, options.Actions);
        optimizer = new(policy.Parameters) { Rate = options.LearningRate };
    }

    public IEnumerable<Variable<T>> Parameters => policy.Parameters;

    /// <summary>The probability of each action for an observation.</summary>
    public T[] Probabilities(T[] observation)
    {
        if (observation.Length != options.Observations) throw new ArgumentException("Wrong number of observations.", nameof(observation));
        return policy.Forward(Variable<T>.From((T[])observation.Clone(), 1, observation.Length)).Softmax().Value.ToArray();
    }

    int Choose(T[] p)
    {
        T u = T.CreateChecked(random.NextDouble());
        for (int a = 0; a < p.Length - 1; a++) { if (u < p[a]) return a; u -= p[a]; }
        return p.Length - 1;
    }

    static T Total(IEnumerable<T> values)
    {
        T s = T.Zero;
        foreach (var v in values) s += v;
        return s;
    }

    /// <summary>Plays <paramref name="episodes"/> episodes, updates the policy once and returns the mean total reward of those episodes.</summary>
    public T Train(IEnvironment<T> environment, int episodes = 10)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(episodes, 1);
        var states = new List<T[]>();
        var actions = new List<int>();
        var returns = new List<T>();
        T total = T.Zero;
        for (int e = 0; e < episodes; e++)
        {
            var rewards = new List<T>();
            var observation = environment.Reset(random);
            for (bool done = false; !done;)
            {
                int action = Choose(Probabilities(observation));
                states.Add(observation);
                actions.Add(action);
                T reward;
                (observation, reward, done) = environment.Step(action);
                rewards.Add(reward);
            }
            total += Total(rewards);
            var g = new T[rewards.Count];
            T running = T.Zero;
            for (int t = rewards.Count - 1; t >= 0; t--) g[t] = running = rewards[t] + options.Discount * running;
            returns.AddRange(g);
        }
        T count = T.CreateChecked(returns.Count);
        T mean = Total(returns) / count;
        T deviation = T.Sqrt(Total(returns.Select(g => (g - mean) * (g - mean))) / count) + T.CreateChecked(1e-8);
        var advantage = Variable<T>.From(returns.Select(g => (g - mean) / deviation).ToArray(), returns.Count);
        var batch = Variable<T>.From(states.SelectMany(s => s).ToArray(), states.Count, options.Observations);
        optimizer.ZeroGrad();
        policy.Forward(batch).LogSoftmax().Pick(actions.ToArray()).Multiply(advantage).Mean().Scale(-T.One).Backward();
        optimizer.Step();
        return total / T.CreateChecked(episodes);
    }
}
