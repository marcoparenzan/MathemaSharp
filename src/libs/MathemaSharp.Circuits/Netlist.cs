// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Globalization;

namespace MathemaSharp.Circuits;

/// <summary>The kinds of part, named by the first letter of a netlist line as in SPICE.</summary>
public enum PartKind { Resistor, Capacitor, Inductor, VoltageSource, CurrentSource, Vcvs, Vccs, Cccs, Ccvs }

/// <summary>The value of an independent source over time.</summary>
public abstract record Waveform
{
    public abstract double At(double time);

    /// <summary>The value used by the DC operating point.</summary>
    public virtual double Dc => At(0);

    public sealed record Constant(double Value) : Waveform
    {
        public override double At(double time) => Value;
    }

    /// <summary><c>ac(amplitude,degrees)</c>: a source of the AC analysis. It is zero at DC.</summary>
    public sealed record Phasor(double Amplitude, double Degrees) : Waveform
    {
        public override double At(double time) => throw new InvalidOperationException("An ac() source has no value in time: use sin(), step() or pulse().");
        public override double Dc => 0;
    }

    /// <summary><c>sin(offset,amplitude,hertz)</c>.</summary>
    public sealed record Sine(double Offset, double Amplitude, double Frequency) : Waveform
    {
        public override double At(double time) => Offset + Amplitude * Math.Sin(2 * Math.PI * Frequency * time);
        public override double Dc => Offset;
    }

    /// <summary><c>step(before,after,time)</c>: <paramref name="Before"/> up to and including <paramref name="Time"/>, then <paramref name="After"/>.</summary>
    public sealed record Step(double Before, double After, double Time) : Waveform
    {
        public override double At(double time) => time > Time ? After : Before;
    }

    /// <summary><c>pulse(low,high,delay,width,period)</c>, with instantaneous edges.</summary>
    public sealed record Pulse(double Low, double High, double Delay, double Width, double Period) : Waveform
    {
        public override double At(double time)
        {
            if (time <= Delay) return Low;
            double into = (time - Delay) % Period;
            return into > 0 && into <= Width ? High : Low;
        }
    }
}

/// <summary>One part. It goes from node <paramref name="A"/>, its + side, to node <paramref name="B"/>; a positive current flows from A to B
/// through the part.</summary>
/// <param name="Kind">What the part is.</param>
/// <param name="Name">Its name, unique in the circuit.</param>
/// <param name="A">The + node.</param>
/// <param name="B">The other node.</param>
/// <param name="Control">The two controlling nodes of E and G, or the name of the controlling source of F and H.</param>
/// <param name="Source">The value, which may change with time for V and I.</param>
/// <param name="Initial">The voltage of a capacitor or the current of an inductor at the start of a transient analysis, written <c>ic=…</c>.</param>
public sealed record Part(PartKind Kind, string Name, string A, string B, IReadOnlyList<string> Control, Waveform Source, double? Initial = null)
{
    /// <summary>The resistance, capacitance, inductance or gain.</summary>
    public double Value => Source.Dc;
}

/// <summary>A circuit as a list of parts. Node <c>0</c> is the ground.</summary>
public sealed class Netlist
{
    public const string Ground = "0";

    private Netlist(IReadOnlyList<Part> parts) => Parts = parts;

    public IReadOnlyList<Part> Parts { get; }

    /// <summary>One part per line: name, two nodes, the control if any, the value. Lines that are empty or start with <c>*</c>, <c>#</c> or <c>%</c>
    /// are skipped. Values take the endings <c>meg k m u n p</c>.</summary>
    public static Netlist Parse(string text) => Parse(text.Split('\n'));

    public static Netlist Parse(IEnumerable<string> lines)
    {
        var parts = new List<Part>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] is '*' or '#' or '%') continue;
            var words = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries).ToList();
            try
            {
                var part = ParsePart(words);
                if (!names.Add(part.Name)) throw new FormatException($"the name {part.Name} is used twice");
                parts.Add(part);
            }
            catch (FormatException e) { throw new FormatException($"netlist line \"{line}\": {e.Message}"); }
        }
        if (parts.Count == 0) throw new FormatException("the netlist is empty");
        foreach (var part in parts.Where(p => p.Kind is PartKind.Cccs or PartKind.Ccvs))
            if (!parts.Any(p => p.Name == part.Control[0] && KeepsCurrent(p.Kind)))
                throw new FormatException($"{part.Name}: {part.Control[0]} must be a voltage source (V, E, H) or an inductor");
        return new(parts);
    }

    /// <summary>True for the parts whose current is an unknown of the system.</summary>
    internal static bool KeepsCurrent(PartKind kind) => kind is PartKind.VoltageSource or PartKind.Vcvs or PartKind.Ccvs or PartKind.Inductor;

    private static Part ParsePart(List<string> words)
    {
        var kind = char.ToUpperInvariant(words[0][0]) switch
        {
            'R' => PartKind.Resistor, 'C' => PartKind.Capacitor, 'L' => PartKind.Inductor, 'V' => PartKind.VoltageSource,
            'I' => PartKind.CurrentSource, 'E' => PartKind.Vcvs, 'G' => PartKind.Vccs, 'F' => PartKind.Cccs, 'H' => PartKind.Ccvs,
            _ => throw new FormatException("unknown kind of part, use R C L V I E G F H"),
        };
        double? initial = null;
        if (words.Count > 0 && words[^1].StartsWith("ic=", StringComparison.OrdinalIgnoreCase))
        {
            if (kind is not (PartKind.Capacitor or PartKind.Inductor)) throw new FormatException("ic= is for capacitors and inductors");
            initial = ParseValue(words[^1][3..]);
            words.RemoveAt(words.Count - 1);
        }
        int controls = kind switch { PartKind.Vcvs or PartKind.Vccs => 2, PartKind.Cccs or PartKind.Ccvs => 1, _ => 0 };
        if (words.Count != 4 + controls) throw new FormatException($"expected name, two nodes, {(controls > 0 ? "the control, " : "")}value");
        var source = ParseWaveform(words[^1]);
        bool independent = kind is PartKind.VoltageSource or PartKind.CurrentSource;
        if (!independent && source is not Waveform.Constant) throw new FormatException("only V and I can change with time");
        if (kind is PartKind.Resistor or PartKind.Capacitor or PartKind.Inductor && !(source.Dc > 0))
            throw new FormatException("the value must be positive");
        return new(kind, words[0], words[1], words[2], words.GetRange(3, controls), source, initial);
    }

    private static Waveform ParseWaveform(string word)
    {
        int open = word.IndexOf('(');
        if (open < 0) return new Waveform.Constant(ParseValue(word));
        if (!word.EndsWith(')')) throw new FormatException($"missing ) in \"{word}\" (write it without spaces)");
        var x = word[(open + 1)..^1].Split(',').Select(ParseValue).ToArray();
        return (word[..open].ToLowerInvariant(), x.Length) switch
        {
            ("ac", 2) => new Waveform.Phasor(x[0], x[1]),
            ("sin", 3) => new Waveform.Sine(x[0], x[1], x[2]),
            ("step", 3) => new Waveform.Step(x[0], x[1], x[2]),
            ("pulse", 5) when x[4] > 0 => new Waveform.Pulse(x[0], x[1], x[2], x[3], x[4]),
            _ => throw new FormatException($"cannot read \"{word}\": use ac(amplitude,degrees), sin(offset,amplitude,hertz), step(before,after,time) or pulse(low,high,delay,width,period)"),
        };
    }

    /// <summary>Reads a number with an optional ending: <c>4.7k</c>, <c>1meg</c>, <c>100n</c>. The decimal separator is the point.</summary>
    public static double ParseValue(string word)
    {
        var text = word.Trim().ToLowerInvariant();
        double factor = 1;
        foreach (var (unit, power) in new[] { ("meg", 1e6), ("k", 1e3), ("m", 1e-3), ("u", 1e-6), ("n", 1e-9), ("p", 1e-12) })
            if (text.Length > unit.Length && text.EndsWith(unit, StringComparison.Ordinal))
            {
                text = text[..^unit.Length];
                factor = power;
                break;
            }
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) && double.IsFinite(x)
            ? x * factor
            : throw new FormatException($"cannot read the value \"{word}\"");
    }
}
