// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;

namespace MathemaSharp.Learning;

/// <summary>One possible outcome of taking an action in a state.</summary>
public readonly record struct Transition<T>(T Probability, int Next, T Reward, bool Done) where T : IFloatingPointIeee754<T>;

/// <summary>A finite Markov decision process: states, actions and the law of what happens next.</summary>
public interface IDecisionProcess<T> where T : IFloatingPointIeee754<T>
{
    int States { get; }
    int Actions { get; }
    int Start { get; }
    IReadOnlyList<Transition<T>> Transitions(int state, int action);
}

/// <summary>Options of <see cref="GridWorld{T}"/>.</summary>
public sealed record GridWorldOptions<T> where T : IFloatingPointIeee754<T>
{
    /// <summary>Reward of a step that does not end the episode.</summary>
    public T StepReward { get; init; } = T.CreateChecked(-0.04);

    /// <summary>Total probability, in [0, 1), that a move goes to one of its two sides instead.</summary>
    public T Slip { get; init; } = T.Zero;
}

/// <summary>
/// A grid drawn with characters: <c>S</c> start, <c>G</c> goal (+1, ends), <c>X</c> pit (−1, ends), <c>#</c> wall, <c>.</c> free.
/// Actions 0 up, 1 right, 2 down, 3 left. With <see cref="GridWorldOptions{T}.Slip"/> the move goes to one of the two sides with that total probability.
/// </summary>
public sealed class GridWorld<T> : IDecisionProcess<T> where T : IFloatingPointIeee754<T>
{
    static readonly (int Row, int Column)[] Moves = [(-1, 0), (0, 1), (1, 0), (0, -1)];
    readonly string[] map;
    readonly Transition<T>[][] table;

    public GridWorld(string[] map, GridWorldOptions<T>? options = null)
    {
        options ??= new();
        T stepReward = options.StepReward, slip = options.Slip, two = T.One + T.One;
        if (map.Length == 0 || map.Any(r => r.Length != map[0].Length || r.Any(c => !"SGX#.".Contains(c))))
            throw new ArgumentException("Rows of equal length made of S, G, X, # and . are expected.", nameof(map));
        if (map.Sum(r => r.Count(c => c == 'S')) != 1) throw new ArgumentException("Exactly one start is expected.", nameof(map));
        if (!(slip >= T.Zero && slip < T.One)) throw new ArgumentOutOfRangeException(nameof(options), "A slip in [0, 1) is expected.");
        this.map = map;
        Columns = map[0].Length;
        States = map.Length * Columns;
        Start = Enumerable.Range(0, States).Single(s => Cell(s) == 'S');
        table = new Transition<T>[States * 4][];
        for (int s = 0; s < States; s++)
            for (int a = 0; a < 4; a++)
            {
                var outcomes = new List<Transition<T>> { Move(s, a, T.One - slip) };
                if (slip > T.Zero) { outcomes.Add(Move(s, (a + 1) % 4, slip / two)); outcomes.Add(Move(s, (a + 3) % 4, slip / two)); }
                table[s * 4 + a] = outcomes.ToArray();
            }

        Transition<T> Move(int s, int a, T p)
        {
            int row = s / Columns + Moves[a].Row, column = s % Columns + Moves[a].Column;
            int next = row < 0 || row >= map.Length || column < 0 || column >= Columns || map[row][column] == '#' ? s : row * Columns + column;
            return Cell(next) switch
            {
                'G' => new(p, next, T.One, true),
                'X' => new(p, next, -T.One, true),
                _ => new(p, next, stepReward, false),
            };
        }
    }

    public int Columns { get; }
    public int States { get; }
    public int Actions => 4;
    public int Start { get; }
    public char Cell(int state) => map[state / Columns][state % Columns];
    public IReadOnlyList<Transition<T>> Transitions(int state, int action) => table[state * 4 + action];

    /// <summary>The grid with an arrow in every free cell.</summary>
    public string Draw(IReadOnlyList<int> policy) => string.Join("\n", Enumerable.Range(0, map.Length).Select(r => string.Join(" ",
        Enumerable.Range(0, Columns).Select(c => map[r][c] is 'G' or 'X' or '#' ? map[r][c] : "^>v<"[policy[r * Columns + c]]))));
}

/// <summary>The value of each action in each state.</summary>
public sealed partial class ActionValues<T> where T : IFloatingPointIeee754<T>
{
    readonly T[] q;

    internal ActionValues(T[] q, int actions) { this.q = q; Actions = actions; }

    public int Actions { get; }
    public T this[int state, int action] => q[state * Actions + action];
    public T Value(int state) => this[state, Best(state)];

    /// <summary>The action of greatest value (ties: the lowest number).</summary>
    public int Best(int state)
    {
        int best = 0;
        for (int a = 1; a < Actions; a++) if (q[state * Actions + a] > q[state * Actions + best]) best = a;
        return best;
    }

    public int[] Policy() => Enumerable.Range(0, q.Length / Actions).Select(Best).ToArray();
}

/// <summary>Options of <see cref="ReinforcementLearning.ValueIteration{T}"/>.</summary>
public sealed record ValueIterationOptions<T> where T : IFloatingPointIeee754<T>
{
    /// <summary>γ in (0, 1].</summary>
    public T Discount { get; init; } = T.CreateChecked(0.99);

    /// <summary>The sweeps stop when no state value changes by this much. The default is 10⁻¹², or 64 machine epsilons for types that cannot resolve it.</summary>
    public T Tolerance { get; init; } = T.Max(T.CreateChecked(1e-12), T.CreateChecked(64) * (T.BitIncrement(T.One) - T.One));

    public int MaxSweeps { get; init; } = 100_000;
}

/// <summary>Options of <see cref="ReinforcementLearning.QLearning{T}"/>.</summary>
public sealed record QLearningOptions<T> where T : IFloatingPointIeee754<T>
{
    public int Episodes { get; init; } = 5000;
    public T Discount { get; init; } = T.CreateChecked(0.99);
    /// <summary>Probability of trying a random action instead of the best known one.</summary>
    public T Exploration { get; init; } = T.CreateChecked(0.1);
    /// <summary>The step after n visits of a state and action is 1 / n^power; 0.5 &lt; power ≤ 1 satisfies the convergence conditions.</summary>
    public T StepPower { get; init; } = T.CreateChecked(0.7);
    public int MaxStepsPerEpisode { get; init; } = 1000;
    public int Seed { get; init; }
}

/// <summary>Solving small decision processes: exactly when the law is known, by trial and error when it is not.</summary>
public static class ReinforcementLearning
{
    /// <summary>The optimal action values from the known law (Bellman, 1957), by repeated sweeps until they change by less than the tolerance.</summary>
    public static ActionValues<T> ValueIteration<T>(IDecisionProcess<T> process, ValueIterationOptions<T>? options = null) where T : IFloatingPointIeee754<T>
    {
        options ??= new();
        T discount = options.Discount;
        CheckDiscount(discount);
        int states = process.States, actions = process.Actions;
        var q = new T[states * actions];
        var v = new T[states];
        Array.Fill(q, T.Zero);
        Array.Fill(v, T.Zero);
        for (int sweep = 0; sweep < options.MaxSweeps; sweep++)
        {
            T change = T.Zero;
            for (int s = 0; s < states; s++)
            {
                T best = T.NegativeInfinity;
                for (int a = 0; a < actions; a++)
                {
                    T sum = T.Zero;
                    foreach (var t in process.Transitions(s, a)) sum += t.Probability * (t.Reward + (t.Done ? T.Zero : discount * v[t.Next]));
                    q[s * actions + a] = sum;
                    best = T.Max(best, sum);
                }
                change = T.Max(change, T.Abs(best - v[s]));
                v[s] = best;
            }
            if (change < options.Tolerance) return new(q, actions);
        }
        throw new ArithmeticException("Value iteration did not converge: with a discount of 1 every policy must end.");
    }

    /// <summary>
    /// Q-learning (Watkins, 1989): the agent only sees what happens after each action and moves Q(s, a) towards reward + γ·max Q(s′, ·).
    /// Returns the values and the total reward of each episode.
    /// </summary>
    public static (ActionValues<T> Values, T[] Returns) QLearning<T>(IDecisionProcess<T> process, QLearningOptions<T>? options = null) where T : IFloatingPointIeee754<T>
    {
        options ??= new();
        CheckDiscount(options.Discount);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.Episodes, 1);
        var random = new Random(options.Seed);
        int actions = process.Actions;
        var q = new T[process.States * actions];
        Array.Fill(q, T.Zero);
        var visits = new int[q.Length];
        var values = new ActionValues<T>(q, actions);
        var returns = new T[options.Episodes];
        Array.Fill(returns, T.Zero);
        for (int e = 0; e < options.Episodes; e++)
        {
            int state = process.Start;
            for (int step = 0; step < options.MaxStepsPerEpisode; step++)
            {
                int action = T.CreateChecked(random.NextDouble()) < options.Exploration ? random.Next(actions) : values.Best(state);
                var outcomes = process.Transitions(state, action);
                T u = T.CreateChecked(random.NextDouble());
                int k = 0;
                while (k < outcomes.Count - 1 && u >= outcomes[k].Probability) u -= outcomes[k++].Probability;
                var t = outcomes[k];
                T target = t.Reward + (t.Done ? T.Zero : options.Discount * values.Value(t.Next));
                int i = state * actions + action;
                q[i] += T.Pow(T.CreateChecked(++visits[i]), -options.StepPower) * (target - q[i]);
                returns[e] += t.Reward;
                if (t.Done) break;
                state = t.Next;
            }
        }
        return (values, returns);
    }

    static void CheckDiscount<T>(T discount) where T : IFloatingPointIeee754<T>
    {
        if (!(discount > T.Zero && discount <= T.One)) throw new ArgumentOutOfRangeException(nameof(discount));
    }
}
