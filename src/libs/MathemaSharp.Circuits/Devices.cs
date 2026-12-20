// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
namespace MathemaSharp.Circuits;

/// <summary>
/// The nonlinear parts. Each one has some controlling voltages x (differences of two node voltages) and gives the current entering each
/// terminal as a function of them, with the derivatives: what Newton's method needs.
/// </summary>
internal sealed class Device
{
    private const double Gmin = 1e-12;

    public required Part Part { get; init; }
    public required int[] Terminals { get; init; }
    public required (int Plus, int Minus)[] Controls { get; init; }

    private double P(string name, double fallback) => Part.Parameters.TryGetValue(name, out var x) ? x : fallback;
    private double Vt => 8.617333262e-5 * P("t", 300);
    private double Sign => Part.Model is "pnp" or "pmos" or "pjf" ? -1 : 1;

    public static Device For(Part part, Mna mna)
    {
        int a = mna.Row(part.A), b = mna.Row(part.B);
        if (part.Kind == PartKind.Diode) return new() { Part = part, Terminals = [a, b], Controls = [(a, b)] };
        int c = mna.Row(part.Control[0]);
        // Q: collector a, base c, emitter b; M and J: drain a, gate c, source b
        return part.Kind == PartKind.Bipolar
            ? new() { Part = part, Terminals = [a, c, b], Controls = [(c, b), (c, a)] }
            : new() { Part = part, Terminals = [a, c, b], Controls = [(c, b), (a, b)] };
    }

    public double[] Read(double[] u) => [.. Controls.Select(x => Mna.At(u, x.Plus) - Mna.At(u, x.Minus))];

    /// <summary>Keeps a junction voltage from jumping up the exponential: the limiting of SPICE.</summary>
    public double[] Limit(double[] wanted, double[] previous)
    {
        var x = (double[])wanted.Clone();
        if (Part.Kind is PartKind.Mosfet or PartKind.Jfet) return x;
        double s = Sign, vt = Vt * (Part.Kind == PartKind.Diode ? P("n", 1) : 1);
        double critical = vt * Math.Log(vt / (Math.Sqrt(2) * P("is", 1e-14)));
        double Junction(double now, double old)
        {
            if (now <= critical || Math.Abs(now - old) <= 2 * vt) return now;
            if (old <= 0) return vt * Math.Log(now / vt);
            double argument = 1 + (now - old) / vt;
            return argument > 0 ? old + vt * Math.Log(argument) : critical;
        }
        for (int k = 0; k < x.Length; k++) x[k] = s * Junction(s * wanted[k], s * previous[k]);
        double bv = P("bv", 0);
        if (Part.Kind == PartKind.Diode && bv > 0 && wanted[0] < -bv + 10 * vt)
            x[0] = -bv - Junction(-(wanted[0] + bv), Math.Max(-(previous[0] + bv), 0));
        return x;
    }

    private static (double Value, double Slope) Exp(double a)
    {
        const double top = 80;
        if (a <= top) { double e = Math.Exp(a); return (e, e); }
        double m = Math.Exp(top);
        return (m * (1 + a - top), m);
    }

    /// <summary>The current entering each terminal and its derivative with respect to each controlling voltage.</summary>
    public (double[] Current, double[,] Slope) Evaluate(double[] x)
    {
        double s = Sign;
        switch (Part.Kind)
        {
            case PartKind.Diode:
            {
                double nvt = P("n", 1) * Vt, i0 = P("is", 1e-14), bv = P("bv", 0);
                var (e, de) = Exp(x[0] / nvt);
                double i = i0 * (e - 1) + Gmin * x[0], g = i0 * de / nvt + Gmin;
                if (bv > 0)
                {
                    double ibv = P("ibv", 1e-3);
                    var (z, dz) = Exp(-(x[0] + bv) / nvt);
                    i -= ibv * z;
                    g += ibv * dz / nvt;
                }
                return ([i, -i], new double[,] { { g }, { -g } });
            }
            case PartKind.Bipolar:
            {
                double vt = Vt, i0 = P("is", 1e-14), bf = P("bf", 100), br = P("br", 1), va = P("va", 0);
                double vbe = s * x[0], vbc = s * x[1];
                var (ef, def) = Exp(vbe / vt);
                var (er, der) = Exp(vbc / vt);
                double f = i0 * (ef - 1), r = i0 * (er - 1), gf = i0 * def / vt, gr = i0 * der / vt;
                double early = va > 0 ? 1 - vbc / va : 1, dEarly = va > 0 ? -1 / va : 0;
                double ic = (f - r) * early - r / br + Gmin * (vbe - 2 * vbc), ib = f / bf + r / br + Gmin * (vbe + vbc);
                double icBe = gf * early + Gmin, icBc = -gr * early + (f - r) * dEarly - gr / br - 2 * Gmin;
                double ibBe = gf / bf + Gmin, ibBc = gr / br + Gmin;
                return ([s * ic, s * ib, -s * (ic + ib)], new double[,] { { icBe, icBc }, { ibBe, ibBc }, { -icBe - ibBe, -icBc - ibBc } });
            }
            default:
            {
                // square law; a JFET is the same with vt = vp and k = 2 idss / vp²
                bool jfet = Part.Kind == PartKind.Jfet;
                double threshold = jfet ? P("vp", -3) : P("vt", 1);
                double k = jfet ? 2 * P("idss", 10e-3) / (threshold * threshold) : P("k", 1e-3);
                double lambda = P("lambda", 0);
                double vgs = s * x[0], vds = s * x[1];
                bool reversed = vds < 0;                       // source and drain exchange their roles
                double g = reversed ? vgs - vds : vgs, d = Math.Abs(vds), over = g - threshold;
                double id = 0, dg = 0, dd = 0;
                if (over > 0)
                {
                    double m = 1 + lambda * d;
                    if (d < over)
                    {
                        double q = over * d - d * d / 2;
                        (id, dg, dd) = (k * q * m, k * d * m, k * ((over - d) * m + q * lambda));
                    }
                    else (id, dg, dd) = (k / 2 * over * over * m, k * over * m, k / 2 * over * over * lambda);
                }
                double i = id, gm = dg, gds = dd;
                if (reversed) (i, gm, gds) = (-id, -dg, dg + dd);
                i += Gmin * vds;
                gds += Gmin;
                return ([s * i, 0, -s * i], new double[,] { { gm, gds }, { 0, 0 }, { -gm, -gds } });
            }
        }
    }
}

/// <summary>Newton's method on the linear system of the circuit plus its nonlinear parts.</summary>
internal static class Newton
{
    private const int Iterations = 200;

    public static void Stamp(double[] matrix, double[]? right, int n, Device device, double[] x)
    {
        var (current, slope) = device.Evaluate(x);
        for (int k = 0; k < device.Terminals.Length; k++)
        {
            int row = device.Terminals[k];
            if (row < 0) continue;
            double offset = -current[k];
            for (int j = 0; j < device.Controls.Length; j++)
            {
                var (plus, minus) = device.Controls[j];
                if (plus >= 0) matrix[row * n + plus] += slope[k, j];
                if (minus >= 0) matrix[row * n + minus] -= slope[k, j];
                offset += slope[k, j] * x[j];
            }
            if (right != null) right[row] += offset;
        }
    }

    /// <summary>Solves from <paramref name="start"/>; null when the iterations do not settle.</summary>
    public static double[]? Solve(double[] matrix, double[] right, int n, IReadOnlyList<Device> devices, double[] start)
    {
        var u = start;
        var at = devices.Select(d => d.Read(start)).ToArray();
        for (int iteration = 0; iteration < Iterations; iteration++)
        {
            var m = (double[])matrix.Clone();
            var r = (double[])right.Clone();
            for (int k = 0; k < devices.Count; k++) Stamp(m, r, n, devices[k], at[k]);
            var next = new Mna.Factored(m, n).Solve(r);
            // settled when the straight line used for each part agrees with the part itself at the new voltages; comparing node voltages
            // instead would fail on a node held only by reverse biased junctions, where rounding noise is large and harmless
            bool settled = iteration > 0;
            for (int k = 0; k < devices.Count; k++)
            {
                var wanted = devices[k].Read(next);
                var limited = devices[k].Limit(wanted, at[k]);
                for (int j = 0; j < wanted.Length && settled; j++) settled = Math.Abs(limited[j] - wanted[j]) <= 1e-6;
                if (settled)
                {
                    var (current, slope) = devices[k].Evaluate(at[k]);
                    var actual = devices[k].Evaluate(wanted).Current;
                    for (int row = 0; row < current.Length && settled; row++)
                    {
                        double line = current[row];
                        for (int j = 0; j < wanted.Length; j++) line += slope[row, j] * (wanted[j] - at[k][j]);
                        settled = Math.Abs(actual[row] - line) <= 1e-10 + 1e-7 * Math.Abs(actual[row]);
                    }
                }
                at[k] = limited;
            }
            u = next;
            if (settled) return u;
        }
        return null;
    }

    /// <summary>As <see cref="Solve"/>; when that fails the sources are raised from zero in small steps.</summary>
    public static double[] Robust(double[] matrix, double[] right, int n, IReadOnlyList<Device> devices, double[] start)
    {
        if (Solve(matrix, right, n, devices, start) is { } direct) return direct;
        var u = new double[n];
        for (int step = 1; step <= 100; step++)
            u = Solve(matrix, [.. right.Select(x => x * step / 100)], n, devices, u)
                ?? throw new CircuitException("Newton's method does not converge; in a transient analysis try a smaller step.");
        return u;
    }
}
