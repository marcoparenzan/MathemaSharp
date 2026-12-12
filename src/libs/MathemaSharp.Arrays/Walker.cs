// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
namespace MathemaSharp.Arrays;

/// <summary>Walks up to three operands of one shape in row-major order, a run of the innermost axis at a time. Neighbouring axes that are
/// dense continuations of each other are merged first, so a contiguous operand is one long run. Offsets are relative to each operand's own.</summary>
internal struct Walker
{
    public int Length;
    public int Stride0, Stride1, Stride2;
    public int Offset0, Offset1, Offset2;

    readonly int[] shape, step0, step1, step2, index;

    public Walker(ReadOnlySpan<int> dimensions, ReadOnlySpan<int> first, ReadOnlySpan<int> second = default, ReadOnlySpan<int> third = default)
    {
        int rank = dimensions.Length;
        Span<int> s = stackalloc int[rank], a = stackalloc int[rank], b = stackalloc int[rank], c = stackalloc int[rank];
        int count = 0;
        for (int i = 0; i < rank; i++)
        {
            if (dimensions[i] == 1) continue;
            int x = first[i], y = second.IsEmpty ? 0 : second[i], z = third.IsEmpty ? 0 : third[i];
            if (count > 0 && a[count - 1] == x * dimensions[i] && b[count - 1] == y * dimensions[i] && c[count - 1] == z * dimensions[i])
            {
                s[count - 1] *= dimensions[i];
                a[count - 1] = x; b[count - 1] = y; c[count - 1] = z;
                continue;
            }
            s[count] = dimensions[i]; a[count] = x; b[count] = y; c[count] = z;
            count++;
        }
        int outer = Math.Max(count - 1, 0);
        Length = count == 0 ? 1 : s[count - 1];
        Stride0 = count == 0 ? 0 : a[count - 1];
        Stride1 = count == 0 ? 0 : b[count - 1];
        Stride2 = count == 0 ? 0 : c[count - 1];
        shape = s[..outer].ToArray();
        step0 = a[..outer].ToArray();
        step1 = b[..outer].ToArray();
        step2 = c[..outer].ToArray();
        index = new int[outer];
        Offset0 = Offset1 = Offset2 = 0;
    }

    /// <summary>Advances to the next run; false when all have been visited. The caller skips empty arrays.</summary>
    public bool Next()
    {
        for (int axis = shape.Length - 1; axis >= 0; axis--)
        {
            Offset0 += step0[axis]; Offset1 += step1[axis]; Offset2 += step2[axis];
            if (++index[axis] < shape[axis]) return true;
            Offset0 -= step0[axis] * shape[axis]; Offset1 -= step1[axis] * shape[axis]; Offset2 -= step2[axis] * shape[axis];
            index[axis] = 0;
        }
        return false;
    }
}
