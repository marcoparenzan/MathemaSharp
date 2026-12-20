// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using MathemaSharp.LinearAlgebra;

namespace MathemaSharp.Circuits;

/// <summary>A circuit without a unique solution: a node with no path to ground, or a loop of voltage sources.</summary>
public sealed class CircuitException(string message) : InvalidOperationException(message);

/// <summary>Modified nodal analysis: the unknowns are the node voltages and the currents of the parts that need one.</summary>
internal sealed class Mna
{
    private readonly Netlist netlist;
    private readonly Dictionary<string, int> nodes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> currents = new(StringComparer.Ordinal);

    public Mna(Netlist netlist)
    {
        this.netlist = netlist;
        foreach (var part in netlist.Parts)
            foreach (var node in Ends(part))
                if (node != Netlist.Ground) nodes.TryAdd(node, nodes.Count);
        foreach (var part in netlist.Parts)
            if (Netlist.KeepsCurrent(part.Kind)) currents.Add(part.Name, nodes.Count + currents.Count);
        Size = nodes.Count + currents.Count;
    }

    private static IEnumerable<string> Ends(Part part)
    {
        yield return part.A;
        yield return part.B;
        if (part.Kind is PartKind.Vcvs or PartKind.Vccs || part.IsNonlinear)
            foreach (var node in part.Control) yield return node;
    }

    public int Size { get; }
    public IReadOnlyList<Device> Devices => devices ??= [.. netlist.Parts.Where(p => p.IsNonlinear).Select(p => Device.For(p, this))];
    private IReadOnlyList<Device>? devices;
    public IEnumerable<string> Nodes => nodes.Keys;
    public int Row(string node) => node == Netlist.Ground ? -1 : nodes[node];
    public int CurrentRow(string name) => currents[name];
    public static double At(double[] u, int row) => row < 0 ? 0 : u[row];
    public double Voltage(double[] u, Part part) => At(u, Row(part.A)) - At(u, Row(part.B));

    /// <summary>
    /// The matrix. <paramref name="step"/> is the time step of a transient analysis, zero for DC: a capacitor is then open and an inductor a
    /// wire. With a step they are resistors of value given by <paramref name="trapezoidal"/>.
    /// </summary>
    public double[] Matrix(double step, bool trapezoidal, bool inductorsAndCapacitors = true)
    {
        var m = new double[Size * Size];
        double order = trapezoidal ? 2 : 1;
        void Add(int row, int column, double value) { if (row >= 0 && column >= 0) m[row * Size + column] += value; }
        void Conductance(int a, int b, int c, int d, double g) { Add(a, c, g); Add(a, d, -g); Add(b, c, -g); Add(b, d, g); }
        void Branch(int a, int b, int j) { Add(a, j, 1); Add(b, j, -1); Add(j, a, 1); Add(j, b, -1); }

        foreach (var part in netlist.Parts)
        {
            int a = Row(part.A), b = Row(part.B);
            switch (part.Kind)
            {
                case PartKind.Resistor: Conductance(a, b, a, b, 1 / part.Value); break;
                case PartKind.Capacitor: if (step > 0) Conductance(a, b, a, b, order * part.Value / step); break;
                case PartKind.Vccs: Conductance(a, b, Row(part.Control[0]), Row(part.Control[1]), part.Value); break;
                case PartKind.VoltageSource: Branch(a, b, CurrentRow(part.Name)); break;
                case PartKind.Inductor:
                {
                    int j = CurrentRow(part.Name);
                    Branch(a, b, j);
                    if (step > 0 && inductorsAndCapacitors) Add(j, j, -order * part.Value / step);
                    break;
                }
                case PartKind.Vcvs:
                {
                    int j = CurrentRow(part.Name);
                    Branch(a, b, j);
                    Add(j, Row(part.Control[0]), -part.Value);
                    Add(j, Row(part.Control[1]), part.Value);
                    break;
                }
                case PartKind.Ccvs:
                {
                    int j = CurrentRow(part.Name);
                    Branch(a, b, j);
                    Add(j, CurrentRow(part.Control[0]), -part.Value);
                    break;
                }
                case PartKind.Cccs:
                    Add(a, CurrentRow(part.Control[0]), part.Value);
                    Add(b, CurrentRow(part.Control[0]), -part.Value);
                    break;
            }
        }
        return m;
    }

    /// <summary>A factored system, solved as many times as needed.</summary>
    public sealed class Factored
    {
        private readonly double[] lu;
        private readonly int[] pivots;
        private readonly int n;

        public Factored(double[] matrix, int n)
        {
            this.n = n;
            lu = (double[])matrix.Clone();
            pivots = new int[n];
            var scale = new double[n];
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++) scale[c] = Math.Max(scale[c], Math.Abs(matrix[r * n + c]));
            bool singular = n > 0 && DenseLinearAlgebra.Lu(lu, n, pivots);
            // a pivot that is only rounding noise, compared with its column, means that the column depends on the others
            for (int k = 0; k < n && !singular; k++) singular = Math.Abs(lu[k * n + k]) <= n * 1e-15 * scale[k];
            if (singular) throw new CircuitException("No unique solution: look for a node without a path to ground, or a loop of voltage sources.");
        }

        public double[] Solve(double[] right)
        {
            var u = (double[])right.Clone();
            if (n > 0) DenseLinearAlgebra.LuSolve(lu, n, pivots, u, 1);
            return u;
        }
    }
}
