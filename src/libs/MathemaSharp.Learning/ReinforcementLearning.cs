// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
namespace MathemaSharp.Learning;

/// <summary>One possible outcome of taking an action in a state.</summary>
public readonly record struct Transition(double Probability, int Next, double Reward, bool Done);

/// <summary>A finite Markov decision process: states, actions and the law of what happens next.</summary>
public interface IDecisionProcess
{
    int States { get; }
    int Actions { get; }
    int Start { get; }
    IReadOnlyList<Transition> Transitions(int state, int action);
}

/// <summary>
/// A grid drawn with characters: <c>S</c> start, <c>G</c> goal (+1, ends), <c>X</c> pit (−1, ends), <c>#</c> wall, <c>.</c> free.
/// Actions 0 up, 1 right, 2 down, 3 left. With <c>slip</c> the move goes to one of the two sides with that total probability.
/// </summary>
public sealed class GridWorld : IDecisionProcess
{
    static readonly (int Row, int Column)[] Moves = [(-1, 0), (0, 1), (1, 0), (0, -1)];
    readonly string[] map;
    readonly Transition[][] table;

    public GridWorld(string[] map, double stepReward = -0.04, double slip = 0)
    {
        if (map.Length == 0 || map.Any(r => r.Length != map[0].Length || r.Any(c => !"SGX#.".Contains(c))))
            throw new ArgumentException("Rows of equal length made of S, G, X, # and . are expected.", nameof(map));
        if (map.Sum(r => r.Count(c => c == 'S')) != 1) throw new ArgumentException("Exactly one start is expected.", nameof(map));
        if (!(slip >= 0 && slip < 1)) throw new ArgumentOutOfRangeException(nameof(slip));
        this.map = map;
        Columns = map[0].Length;
        States = map.Length * Columns;
        Start = Enumerable.Range(0, States).Single(s => Cell(s) == 'S');
        table = new Transition[States * 4][];
        for (int s = 0; s < States; s++)
            for (int a = 0; a < 4; a++)
            {
                var outcomes = new List<Transition> { Move(s, a, 1 - slip) };
                if (slip > 0) { outcomes.Add(Move(s, (a + 1) % 4, slip / 2)); outcomes.Add(Move(s, (a + 3) % 4, slip / 2)); }
                table[s * 4 + a] = outcomes.ToArray();
            }

        Transition Move(int s, int a, double p)
        {
            int row = s / Columns + Moves[a].Row, column = s % Columns + Moves[a].Column;
            int next = row < 0 || row >= map.Length || column < 0 || column >= Columns || map[row][column] == '#' ? s : row * Columns + column;
            return Cell(next) switch
            {
                'G' => new(p, next, 1, true),
                'X' => new(p, next, -1, true),
                _ => new(p, next, stepReward, false),
            };
        }
    }

    public int Columns { get; }
    public int States { get; }
    public int Actions => 4;
    public int Start { get; }
    public char Cell(int state) => map[state / Columns][state % Columns];
    public IReadOnlyList<Transition> Transitions(int state, int action) => table[state * 4 + action];

    /// <summary>The grid with an arrow in every free cell.</summary>
    public string Draw(IReadOnlyList<int> policy) => string.Join("\n", Enumerable.Range(0, map.Length).Select(r => string.Join(" ",
        Enumerable.Range(0, Columns).Select(c => map[r][c] is 'G' or 'X' or '#' ? map[r][c] : "^>v<"[policy[r * Columns + c]]))));
}

/// <summary>The value of each action in each state.</summary>
public sealed class ActionValues
{
    readonly double[] q;

    internal ActionValues(double[] q, int actions) { this.q = q; Actions = actions; }

    public int Actions { get; }
    public double this[int state, int action] => q[state * Actions + action];
    public double Value(int state) => this[state, Best(state)];

    /// <summary>The action of greatest value (ties: the lowest number).</summary>
    public int Best(int state)
    {
        int best = 0;
        for (int a = 1; a < Actions; a++) if (q[state * Actions + a] > q[state * Actions + best]) best = a;
        return best;
    }

    public int[] Policy() => Enumerable.Range(0, q.Length / Actions).Select(Best).ToArray();
}

/// <summary>Options of <see cref="ReinforcementLearning.QLearning"/>.</summary>
public sealed record QLearningOptions
{
    public int Episodes { get; init; } = 5000;
    public double Discount { get; init; } = 0.99;
    /// <summary>Probability of trying a random action instead of the best known one.</summary>
    public double Exploration { get; init; } = 0.1;
    /// <summary>The step after n visits of a state and action is 1 / n^power; 0.5 &lt; power ≤ 1 satisfies the convergence conditions.</summary>
    public double StepPower { get; init; } = 0.7;
    public int MaxStepsPerEpisode { get; init; } = 1000;
    public int Seed { get; init; }
}

/// <summary>Solving small decision processes: exactly when the law is known, by trial and error when it is not.</summary>
public static class ReinforcementLearning
{
    /// <summary>The optimal action values from the known law (Bellman, 1957), by repeated sweeps until they change by less than <paramref name="tolerance"/>.</summary>
    public static ActionValues ValueIteration(IDecisionProcess process, double discount = 0.99, double tolerance = 1e-12, int maxSweeps = 100_000)
    {
        CheckDiscount(discount);
        int states = process.States, actions = process.Actions;
        var q = new double[states * actions];
        var v = new double[states];
        for (int sweep = 0; sweep < maxSweeps; sweep++)
        {
            double change = 0;
            for (int s = 0; s < states; s++)
            {
                double best = double.NegativeInfinity;
                for (int a = 0; a < actions; a++)
                {
                    double sum = 0;
                    foreach (var t in process.Transitions(s, a)) sum += t.Probability * (t.Reward + (t.Done ? 0 : discount * v[t.Next]));
                    q[s * actions + a] = sum;
                    best = Math.Max(best, sum);
                }
                change = Math.Max(change, Math.Abs(best - v[s]));
                v[s] = best;
            }
            if (change < tolerance) return new(q, actions);
        }
        throw new ArithmeticException("Value iteration did not converge: with a discount of 1 every policy must end.");
    }

    /// <summary>
    /// Q-learning (Watkins, 1989): the agent only sees what happens after each action and moves Q(s, a) towards reward + γ·max Q(s′, ·).
    /// Returns the values and the total reward of each episode.
    /// </summary>
    public static (ActionValues Values, double[] Returns) QLearning(IDecisionProcess process, QLearningOptions? options = null)
    {
        options ??= new();
        CheckDiscount(options.Discount);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.Episodes, 1);
        var random = new Random(options.Seed);
        int actions = process.Actions;
        var q = new double[process.States * actions];
        var visits = new int[q.Length];
        var values = new ActionValues(q, actions);
        var returns = new double[options.Episodes];
        for (int e = 0; e < options.Episodes; e++)
        {
            int state = process.Start;
            for (int step = 0; step < options.MaxStepsPerEpisode; step++)
            {
                int action = random.NextDouble() < options.Exploration ? random.Next(actions) : values.Best(state);
                var outcomes = process.Transitions(state, action);
                double u = random.NextDouble();
                int k = 0;
                while (k < outcomes.Count - 1 && u >= outcomes[k].Probability) u -= outcomes[k++].Probability;
                var t = outcomes[k];
                double target = t.Reward + (t.Done ? 0 : options.Discount * values.Value(t.Next));
                int i = state * actions + action;
                q[i] += Math.Pow(++visits[i], -options.StepPower) * (target - q[i]);
                returns[e] += t.Reward;
                if (t.Done) break;
                state = t.Next;
            }
        }
        return (values, returns);
    }

    static void CheckDiscount(double discount)
    {
        if (!(discount > 0 && discount <= 1)) throw new ArgumentOutOfRangeException(nameof(discount));
    }
}
