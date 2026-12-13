using System.Numerics;
using MathemaSharp.Arrays;

namespace MathemaSharp.Quantum;

/// <summary>Spin-1/2 operators. Computational basis {|0⟩,|1⟩}: eigenstates of Z with eigenvalues +1,-1. Generic: <c>Pauli&lt;double&gt;.X</c>, <c>Pauli&lt;Decimal128&gt;.Y</c>...</summary>
public static class Pauli<T> where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
{
    public static ComplexMatrix<T> I => ComplexMatrix<T>.Identity(2);

    public static ComplexMatrix<T> X => new(NDArray<Complex<T>>.Wrap([Complex<T>.Zero, Complex<T>.One, Complex<T>.One, Complex<T>.Zero], 2, 2));

    public static ComplexMatrix<T> Y => new(NDArray<Complex<T>>.Wrap([Complex<T>.Zero, -Complex<T>.ImaginaryOne, Complex<T>.ImaginaryOne, Complex<T>.Zero], 2, 2));

    public static ComplexMatrix<T> Z => new(NDArray<Complex<T>>.Wrap([Complex<T>.One, Complex<T>.Zero, Complex<T>.Zero, -Complex<T>.One], 2, 2));
}

/// <summary>Basis states and common combinations of a single qubit, as kets (array of two amplitudes).</summary>
public static class QubitStates<T> where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
{
    private static T InvSqrt2 => T.One / T.Sqrt(T.CreateChecked(2));

    public static Complex<T>[] Zero => [Complex<T>.One, Complex<T>.Zero];
    public static Complex<T>[] One => [Complex<T>.Zero, Complex<T>.One];
    public static Complex<T>[] Plus => [InvSqrt2, InvSqrt2];
    public static Complex<T>[] Minus => [InvSqrt2, -InvSqrt2];
    public static Complex<T>[] PlusI => [InvSqrt2, new Complex<T>(T.Zero, InvSqrt2)];
    public static Complex<T>[] MinusI => [InvSqrt2, new Complex<T>(T.Zero, -InvSqrt2)];

    /// <summary>α|0⟩+β|1⟩ normalizzato. Richiede |α|²+|β|² &gt; 0.</summary>
    public static Complex<T>[] Superposition(Complex<T> alpha, Complex<T> beta) => QuantumAlgorithms.Normalize<T>([alpha, beta]);
}
