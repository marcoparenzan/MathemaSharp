// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;

namespace MathemaSharp.Neural;

/// <summary>A task where an agent observes numbers, chooses one of a few actions and receives a reward, until the episode ends.</summary>
public interface IEnvironment
{
    int Observations { get; }
    int Actions { get; }
    /// <summary>Starts an episode and returns the first observation.</summary>
    double[] Reset(Random random);
    (double[] Observation, double Reward, bool Done) Step(int action);
}

/// <summary>
/// The pole on a cart (Barto, Sutton and Anderson, 1983) with the constants of the common benchmark: push left or right to keep the pole up;
/// reward 1 per step, at most <see cref="MaxSteps"/>. The episode ends when the pole leans more than 12° or the cart leaves ±2.4.
/// </summary>
public sealed class CartPole : IEnvironment
{
    public const int MaxSteps = 500;
    double x, v, angle, spin;
    int steps;

    public int Observations => 4;
    public int Actions => 2;

    public double[] Reset(Random random)
    {
        double Small() => random.NextDouble() * 0.1 - 0.05;
        (x, v, angle, spin, steps) = (Small(), Small(), Small(), Small(), 0);
        return [x, v, angle, spin];
    }

    public (double[] Observation, double Reward, bool Done) Step(int action)
    {
        const double gravity = 9.8, cart = 1.0, pole = 0.1, half = 0.5, force = 10, dt = 0.02;
        double f = action == 1 ? force : -force, sin = Math.Sin(angle), cos = Math.Cos(angle);
        double temp = (f + pole * half * spin * spin * sin) / (cart + pole);
        double angular = (gravity * sin - cos * temp) / (half * (4.0 / 3 - pole * cos * cos / (cart + pole)));
        double linear = temp - pole * half * angular * cos / (cart + pole);
        x += dt * v; v += dt * linear; angle += dt * spin; spin += dt * angular;
        steps++;
        bool done = Math.Abs(x) > 2.4 || Math.Abs(angle) > 12 * Math.PI / 180 || steps >= MaxSteps;
        return ([x, v, angle, spin], 1, done);
    }
}

/// <summary>
/// REINFORCE (Williams, 1992) with a normalised baseline: play some episodes, then make more likely the actions that were followed
/// by more discounted reward than usual. The policy is a perceptron whose outputs are the logits of the actions.
/// </summary>
public sealed class PolicyGradient<T> : IModule<T> where T : IFloatingPointIeee754<T>
{
    readonly Perceptron<T> policy;
    readonly Adam<T> optimizer;
    readonly Random random;
    readonly double discount;
    readonly int observations;

    public PolicyGradient(int observations, int actions, int hidden = 32, double learningRate = 0.01, double discount = 0.99, int seed = 0)
    {
        if (!(discount > 0 && discount <= 1)) throw new ArgumentOutOfRangeException(nameof(discount));
        this.observations = observations;
        this.discount = discount;
        random = new Random(seed);
        policy = new(new Random(seed + 1), observations, hidden, actions);
        optimizer = new(policy.Parameters, learningRate);
    }

    public IEnumerable<Tensor<T>> Parameters => policy.Parameters;

    /// <summary>The probability of each action for an observation.</summary>
    public double[] Probabilities(double[] observation)
    {
        if (observation.Length != observations) throw new ArgumentException("Wrong number of observations.", nameof(observation));
        var x = Tensor<T>.From(observation.Select(v => T.CreateChecked(v)).ToArray(), 1, observations);
        return policy.Forward(x).Softmax().Data.Select(v => double.CreateChecked(v)).ToArray();
    }

    int Choose(double[] p)
    {
        double u = random.NextDouble();
        for (int a = 0; a < p.Length - 1; a++) { if (u < p[a]) return a; u -= p[a]; }
        return p.Length - 1;
    }

    /// <summary>Plays <paramref name="episodes"/> episodes, updates the policy once and returns the mean total reward of those episodes.</summary>
    public double Train(IEnvironment environment, int episodes = 10)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(episodes, 1);
        var states = new List<double[]>();
        var actions = new List<int>();
        var returns = new List<double>();
        double total = 0;
        for (int e = 0; e < episodes; e++)
        {
            var rewards = new List<double>();
            var observation = environment.Reset(random);
            for (bool done = false; !done;)
            {
                int action = Choose(Probabilities(observation));
                states.Add(observation);
                actions.Add(action);
                double reward;
                (observation, reward, done) = environment.Step(action);
                rewards.Add(reward);
            }
            total += rewards.Sum();
            var g = new double[rewards.Count];
            double running = 0;
            for (int t = rewards.Count - 1; t >= 0; t--) g[t] = running = rewards[t] + discount * running;
            returns.AddRange(g);
        }
        double mean = returns.Average(), deviation = Math.Sqrt(returns.Average(g => (g - mean) * (g - mean))) + 1e-8;
        var advantage = Tensor<T>.From(returns.Select(g => T.CreateChecked((g - mean) / deviation)).ToArray(), returns.Count);
        var batch = Tensor<T>.From(states.SelectMany(s => s).Select(v => T.CreateChecked(v)).ToArray(), states.Count, observations);
        optimizer.ZeroGrad();
        policy.Forward(batch).LogSoftmax().Pick(actions.ToArray()).Multiply(advantage).Mean().Scale(-T.One).Backward();
        optimizer.Step();
        return total / episodes;
    }
}
