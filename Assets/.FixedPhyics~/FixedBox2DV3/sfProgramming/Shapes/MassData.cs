using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Box2DSharp.Common;
using Unity.Entities;

namespace FixedBox2DV3.sfProgramming.Shapes
{
    /// <summary>
    /// Shape-level mass properties computed from geometry and density.
    /// 32 bytes, naturally aligned to cache line boundary.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct MassData : IComponentData
    {
        /// <summary>
        /// The mass of the shape (kg). Computed from area * density.
        /// </summary>
        public FP Mass;

        /// <summary>
        /// The position of the shape's centroid relative to the shape's origin.
        /// Used by the solver to compute the body's composite center of mass.
        /// </summary>
        public FVector2 Center;

        /// <summary>
        /// The rotational inertia of the shape about the local origin (kg*m^2).
        /// Transferred to body-level inertia via parallel axis theorem.
        /// </summary>
        public FP RotationalInertia;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static MassData Create(FP mass, FVector2 center, FP rotationalInertia)
        {
            return new MassData
            {
                Mass = mass,
                Center = center,
                RotationalInertia = rotationalInertia,
            };
        }

        public static readonly MassData Zero = default;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static MassData Combine(in MassData a, in MassData b)
        {
            FP totalMass = a.Mass + b.Mass;
            if (totalMass == FP.Zero)
                return Zero;

            FP invTotal = FP.One / totalMass;
            FVector2 center = new FVector2(
                (a.Mass * a.Center.X + b.Mass * b.Center.X) * invTotal,
                (a.Mass * a.Center.Y + b.Mass * b.Center.Y) * invTotal
            );

            FP dxA = a.Center.X - center.X;
            FP dyA = a.Center.Y - center.Y;
            FP dxB = b.Center.X - center.X;
            FP dyB = b.Center.Y - center.Y;

            FP inertia = a.RotationalInertia + a.Mass * (dxA * dxA + dyA * dyA)
                       + b.RotationalInertia + b.Mass * (dxB * dxB + dyB * dyB);

            return new MassData
            {
                Mass = totalMass,
                Center = center,
                RotationalInertia = inertia,
            };
        }
    }
}
