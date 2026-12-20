// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Numerics;

namespace MathemaSharp.Circuits;

/// <summary>Voltage, current and absorbed power of one part, with the passive sign convention.</summary>
public readonly record struct PartState(double Voltage, double Current)
{
    public double Power => Voltage * Current;
}

/// <summary>The DC operating point.</summary>
public sealed record DcSolution(IReadOnlyDictionary<string, double> NodeVoltages, IReadOnlyDictionary<string, PartState> Parts);

/// <summary>How a capacitor or an inductor is replaced at each time step.</summary>
public enum Integration { Trapezoidal, BackwardEuler }

/// <summary>Node voltages and part states at the times <c>k·step</c>.</summary>
public sealed record TransientSolution(double[] Time, IReadOnlyDictionary<string, double[]> NodeVoltages,
    IReadOnlyDictionary<string, double[]> Voltages, IReadOnlyDictionary<string, double[]> Currents);

/// <summary>The steady state at each frequency, as complex amplitudes.</summary>
public sealed record AcSolution(double[] Frequency, IReadOnlyDictionary<string, Complex[]> NodeVoltages,
    IReadOnlyDictionary<string, Complex[]> Voltages, IReadOnlyDictionary<string, Complex[]> Currents);

public static class CircuitAnalysis
{
    /// <summary>
    /// The sinusoidal steady state at the given frequencies, in hertz. A source written as a number or <c>ac(amplitude,degrees)</c> has that
    /// amplitude; <c>sin()</c> gives its amplitude with phase zero. The complex system is solved as a real one of twice the size.
    /// </summary>
    /// <exception cref="CircuitException">The circuit has no unique solution at some frequency.</exception>
    public static AcSolution Ac(Netlist netlist, IReadOnlyList<double> frequencies)
    {
        ArgumentNullException.ThrowIfNull(netlist);
        ArgumentNullException.ThrowIfNull(frequencies);
        if (frequencies.Count == 0 || frequencies.Any(f => !(f > 0) || !double.IsFinite(f))) throw new ArgumentException("Frequencies must be positive.");
        var mna = new Mna(netlist);
        int n = mna.Size, count = frequencies.Count;
        var parts = netlist.Parts;
        var node = mna.Nodes.ToDictionary(x => x, _ => new Complex[count]);
        var voltage = parts.ToDictionary(p => p.Name, _ => new Complex[count]);
        var current = parts.ToDictionary(p => p.Name, _ => new Complex[count]);
        var real = mna.Matrix(0, false, inductorsAndCapacitors: false);
        bool small = mna.Devices.Count > 0;
        if (small)
        {
            // small signals: each nonlinear part is replaced by its derivatives at the DC operating point
            var operating = OperatingPoint(mna, netlist);
            foreach (var d in mna.Devices) Newton.Stamp(real, null, n, d, d.Read(operating));
        }

        Complex Source(Part p) => p.Source switch
        {
            Waveform.Constant c => small ? 0 : c.Value,     // with nonlinear parts a constant source is a bias
            Waveform.Phasor a => Complex.FromPolarCoordinates(a.Amplitude, a.Degrees * Math.PI / 180),
            Waveform.Sine s => s.Amplitude,
            _ => throw new ArgumentException($"{p.Name}: an AC analysis needs a number, ac() or sin()."),
        };

        for (int f = 0; f < count; f++)
        {
            double w = 2 * Math.PI * frequencies[f];
            var imaginary = new double[n * n];
            void Add(int row, int column, double value) { if (row >= 0 && column >= 0) imaginary[row * n + column] += value; }
            foreach (var p in parts)
            {
                int a = mna.Row(p.A), b = mna.Row(p.B);
                if (p.Kind == PartKind.Capacitor)
                {
                    double y = w * p.Value;
                    Add(a, a, y); Add(a, b, -y); Add(b, a, -y); Add(b, b, y);
                }
                else if (p.Kind == PartKind.Inductor) Add(mna.CurrentRow(p.Name), mna.CurrentRow(p.Name), -w * p.Value);
            }
            var big = new double[4 * n * n];
            var right = new double[2 * n];
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    big[r * 2 * n + c] = big[(r + n) * 2 * n + c + n] = real[r * n + c];
                    big[r * 2 * n + c + n] = -imaginary[r * n + c];
                    big[(r + n) * 2 * n + c] = imaginary[r * n + c];
                }
            foreach (var p in parts)
            {
                if (p.Kind == PartKind.VoltageSource)
                {
                    int j = mna.CurrentRow(p.Name);
                    (right[j], right[j + n]) = (Source(p).Real, Source(p).Imaginary);
                }
                else if (p.Kind == PartKind.CurrentSource)
                {
                    var re = new double[n];
                    var im = new double[n];
                    Inject(re, mna, p, Source(p).Real);
                    Inject(im, mna, p, Source(p).Imaginary);
                    for (int r = 0; r < n; r++) { right[r] += re[r]; right[r + n] += im[r]; }
                }
            }
            var u = new Mna.Factored(big, 2 * n).Solve(right);
            Complex At(int row) => row < 0 ? Complex.Zero : new Complex(u[row], u[row + n]);
            foreach (var x in mna.Nodes) node[x][f] = At(mna.Row(x));
            foreach (var p in parts)
            {
                var v = At(mna.Row(p.A)) - At(mna.Row(p.B));
                voltage[p.Name][f] = v;
                current[p.Name][f] = p.IsNonlinear ? Complex.Zero : p.Kind switch
                {
                    PartKind.Resistor => v / p.Value,
                    PartKind.Capacitor => v * new Complex(0, w * p.Value),
                    PartKind.CurrentSource => Source(p),
                    PartKind.Vccs => p.Value * (At(mna.Row(p.Control[0])) - At(mna.Row(p.Control[1]))),
                    PartKind.Cccs => p.Value * At(mna.CurrentRow(p.Control[0])),
                    _ => At(mna.CurrentRow(p.Name)),
                };
            }
        }
        return new([.. frequencies], node, voltage, current);
    }

    private static double[] OperatingPoint(Mna mna, Netlist netlist)
    {
        var right = new double[mna.Size];
        foreach (var part in netlist.Parts)
        {
            if (part.Kind == PartKind.VoltageSource) right[mna.CurrentRow(part.Name)] = part.Source.Dc;
            else if (part.Kind == PartKind.CurrentSource) Inject(right, mna, part, part.Source.Dc);
        }
        var matrix = mna.Matrix(0, false);
        return mna.Devices.Count == 0
            ? new Mna.Factored(matrix, mna.Size).Solve(right)
            : Newton.Robust(matrix, right, mna.Size, mna.Devices, new double[mna.Size]);
    }

    /// <summary>The DC operating point: capacitors are open, inductors are wires, sources have their DC value.</summary>
    /// <exception cref="CircuitException">The circuit has no unique solution.</exception>
    public static DcSolution Dc(Netlist netlist)
    {
        ArgumentNullException.ThrowIfNull(netlist);
        var mna = new Mna(netlist);
        var u = OperatingPoint(mna, netlist);
        var states = netlist.Parts.ToDictionary(p => p.Name, p => new PartState(mna.Voltage(u, p), p.Kind switch
        {
            PartKind.Resistor => mna.Voltage(u, p) / p.Value,
            PartKind.Capacitor => 0,
            PartKind.Diode or PartKind.Bipolar or PartKind.Mosfet or PartKind.Jfet => DeviceCurrent(mna, u, p),
            PartKind.CurrentSource => p.Source.Dc,
            PartKind.Vccs => p.Value * (Mna.At(u, mna.Row(p.Control[0])) - Mna.At(u, mna.Row(p.Control[1]))),
            PartKind.Cccs => p.Value * u[mna.CurrentRow(p.Control[0])],
            _ => u[mna.CurrentRow(p.Name)],
        }));
        return new(mna.Nodes.ToDictionary(n => n, n => u[mna.Row(n)]), states);
    }

    /// <summary>
    /// The response in time with a constant step. The state at time zero is given by the <c>ic=</c> values: a capacitor without one starts at
    /// 0 V, an inductor at 0 A. A source that jumps at time zero should use <c>step(before,after,0)</c>.
    /// </summary>
    public static TransientSolution Transient(Netlist netlist, double step, double end, Integration method = Integration.Trapezoidal)
    {
        ArgumentNullException.ThrowIfNull(netlist);
        if (!(step > 0) || !(end > 0) || !double.IsFinite(end)) throw new ArgumentException("Step and end time must be positive.");
        double count = Math.Round(end / step);
        if (count is < 1 or > 2_000_000) throw new ArgumentException("The number of steps must be between 1 and 2 000 000.");
        int steps = (int)count;
        var mna = new Mna(netlist);
        var parts = netlist.Parts;
        var voltage = parts.ToDictionary(p => p.Name, _ => new double[steps + 1]);
        var current = parts.ToDictionary(p => p.Name, _ => new double[steps + 1]);
        var node = mna.Nodes.ToDictionary(n => n, _ => new double[steps + 1]);
        var time = new double[steps + 1];

        Initial(mna, netlist, step * 1e-6, voltage, current, node);

        bool trapezoidal = method == Integration.Trapezoidal;
        var matrix = mna.Matrix(step, trapezoidal);
        var system = mna.Devices.Count == 0 ? new Mna.Factored(matrix, mna.Size) : null;
        var last = new double[mna.Size];
        foreach (var n in mna.Nodes) last[mna.Row(n)] = node[n][0];
        double order = trapezoidal ? 2 : 1;
        for (int k = 1; k <= steps; k++)
        {
            double t = time[k] = k * step;
            var right = new double[mna.Size];
            foreach (var p in parts)
            {
                switch (p.Kind)
                {
                    case PartKind.VoltageSource: right[mna.CurrentRow(p.Name)] = p.Source.At(t); break;
                    case PartKind.CurrentSource: Inject(right, mna, p, p.Source.At(t)); break;
                    case PartKind.Capacitor:
                    {
                        // i = G v - history
                        double g = order * p.Value / step;
                        double history = g * voltage[p.Name][k - 1] + (trapezoidal ? current[p.Name][k - 1] : 0);
                        Inject(right, mna, p, -history);
                        break;
                    }
                    case PartKind.Inductor:
                    {
                        double r = order * p.Value / step;
                        right[mna.CurrentRow(p.Name)] = -r * current[p.Name][k - 1] - (trapezoidal ? voltage[p.Name][k - 1] : 0);
                        break;
                    }
                }
            }
            var u = system?.Solve(right) ?? Newton.Robust(matrix, right, mna.Size, mna.Devices, last);
            last = u;
            foreach (var n in mna.Nodes) node[n][k] = u[mna.Row(n)];
            foreach (var p in parts)
            {
                double v = mna.Voltage(u, p);
                current[p.Name][k] = p.Kind == PartKind.Capacitor
                    ? order * p.Value / step * (v - voltage[p.Name][k - 1]) - (trapezoidal ? current[p.Name][k - 1] : 0)
                    : Current(mna, u, p, t);
                voltage[p.Name][k] = v;
            }
        }
        return new(time, node, voltage, current);
    }

    /// <summary>
    /// The state just after time zero, from one backward Euler step a million times shorter than the steps of the analysis: capacitors keep
    /// their voltage and inductors their current, and everything else follows. This also works where a DC circuit would not, as with two
    /// capacitors in parallel. A capacitor whose voltage must jump at once (one directly across a source that jumps) starts at the new
    /// voltage with no current; the same for the current of an inductor.
    /// </summary>
    private static void Initial(Mna mna, Netlist netlist, double h, Dictionary<string, double[]> voltage, Dictionary<string, double[]> current,
        Dictionary<string, double[]> node)
    {
        double[] Small(double step)
        {
            var right = new double[mna.Size];
            foreach (var p in netlist.Parts)
            {
                double start = p.Initial ?? 0;
                switch (p.Kind)
                {
                    case PartKind.VoltageSource: right[mna.CurrentRow(p.Name)] = p.Source.At(h); break;
                    case PartKind.CurrentSource: Inject(right, mna, p, p.Source.At(h)); break;
                    case PartKind.Capacitor: Inject(right, mna, p, -p.Value / step * start); break;
                    case PartKind.Inductor: right[mna.CurrentRow(p.Name)] = -p.Value / step * start; break;
                }
            }
            var matrix = mna.Matrix(step, false);
            return mna.Devices.Count == 0
                ? new Mna.Factored(matrix, mna.Size).Solve(right)
                : Newton.Robust(matrix, right, mna.Size, mna.Devices, new double[mna.Size]);
        }

        // two sizes of the small step, extrapolated to zero size
        var full = Small(h);
        var half = Small(h / 2);
        var u = half.Select((x, k) => 2 * x - full[k]).ToArray();
        foreach (var n in mna.Nodes) node[n][0] = u[mna.Row(n)];
        foreach (var p in netlist.Parts)
        {
            double v = mna.Voltage(u, p), i = Current(mna, u, p, h), start = p.Initial ?? 0;
            if (p.Kind == PartKind.Capacitor) i = 2 * p.Value / (h / 2) * (mna.Voltage(half, p) - start) - p.Value / h * (mna.Voltage(full, p) - start);
            // no jump: the value that cannot change is reported exactly
            if (p.Kind == PartKind.Capacitor)
                (v, i) = Math.Abs(v - start) > 1e-3 * Math.Max(1, Math.Abs(start)) ? (v, 0) : (start, i);
            if (p.Kind == PartKind.Inductor)
                (v, i) = Math.Abs(i - start) > 1e-3 * Math.Max(1, Math.Abs(start)) ? (0, i) : (v, start);
            (voltage[p.Name][0], current[p.Name][0]) = (v, i);
        }
    }

    /// <summary>The current of the parts that are not capacitors.</summary>
    private static double Current(Mna mna, double[] u, Part p, double time) => p.IsNonlinear ? DeviceCurrent(mna, u, p) : p.Kind switch
    {
        PartKind.Resistor => mna.Voltage(u, p) / p.Value,
        PartKind.Capacitor => 0,
        PartKind.CurrentSource => p.Source.At(time),
        PartKind.Vccs => p.Value * (Mna.At(u, mna.Row(p.Control[0])) - Mna.At(u, mna.Row(p.Control[1]))),
        PartKind.Cccs => p.Value * u[mna.CurrentRow(p.Control[0])],
        _ => u[mna.CurrentRow(p.Name)],
    };

    /// <summary>The current entering the first terminal: anode, collector or drain.</summary>
    private static double DeviceCurrent(Mna mna, double[] u, Part p)
    {
        var device = mna.Devices.First(d => d.Part.Name == p.Name);
        return device.Evaluate(device.Read(u)).Current[0];
    }

    private static void Inject(double[] right, Mna mna, Part part, double current)
    {
        int a = mna.Row(part.A), b = mna.Row(part.B);
        if (a >= 0) right[a] -= current;
        if (b >= 0) right[b] += current;
    }
}
