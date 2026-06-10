using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    [StructLayout(LayoutKind.Sequential)]
    public struct ManifoldPoint
    {
        public FVector2 Point;
        public FVector2 AnchorA;
        public FVector2 AnchorB;
        public FP Separation;
        public FP NormalImpulse;
        public FP TangentImpulse;
        public FP MaxNormalImpulse;
        public FP NormalVelocity;
        public ushort Id;
        public bool Persisted;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Manifold
    {
        public ManifoldPoint Point1;
        public ManifoldPoint Point2;
        public FVector2 Normal;
        public int PointCount;

        public Span<ManifoldPoint> Points
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => MemoryMarshal.CreateSpan(ref Point1, 2);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DistanceCache
    {
        public ushort Count;
        public FixedArray3<byte> IndexA;
        public FixedArray3<byte> IndexB;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DistanceProxy
    {
        public FixedArray8<FVector2> Points;
        public int Count;
        public FP Radius;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DistanceInput
    {
        public DistanceProxy ProxyA;
        public DistanceProxy ProxyB;
        public Transform TransformA;
        public Transform TransformB;
        public bool UseRadii;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DistanceOutput
    {
        public FVector2 PointA;
        public FVector2 PointB;
        public FP Distance;
        public int Iterations;
        public int SimplexCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SegmentDistanceResult
    {
        public FVector2 Closest1;
        public FVector2 Closest2;
        public FP Fraction1;
        public FP Fraction2;
        public FP DistanceSquared;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct TOIInput
    {
        public DistanceProxy ProxyA;
        public DistanceProxy ProxyB;
        public Sweep SweepA;
        public Sweep SweepB;
        public FP TMax;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ShapeCastPairInput
    {
        public DistanceProxy ProxyA;
        public DistanceProxy ProxyB;
        public Transform TransformA;
        public Transform TransformB;
        public FVector2 TranslationB;
        public FP MaxFraction;
    }

    public enum TOIState
    {
        Unknown,
        Failed,
        Overlapped,
        Hit,
        Separated
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct TOIOutput
    {
        public TOIState State;
        public FP T;
    }
}
