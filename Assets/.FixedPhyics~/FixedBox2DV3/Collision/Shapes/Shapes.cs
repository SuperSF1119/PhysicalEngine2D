using System.Runtime.InteropServices;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    [StructLayout(LayoutKind.Sequential)]
    public struct Circle
    {
        public FVector2 Center;
        public FP Radius;

        public Circle(FVector2 center, FP radius)
        {
            Center = center;
            Radius = radius;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Capsule
    {
        public FVector2 Center1;
        public FVector2 Center2;
        public FP Radius;

        public Capsule(FVector2 center1, FVector2 center2, FP radius)
        {
            Center1 = center1;
            Center2 = center2;
            Radius = radius;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Segment
    {
        public FVector2 Point1;
        public FVector2 Point2;

        public Segment(FVector2 point1, FVector2 point2)
        {
            Point1 = point1;
            Point2 = point2;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Polygon
    {
        public FixedArray8<FVector2> Vertices;
        public FixedArray8<FVector2> Normals;
        public FVector2 Centroid;
        public FP Radius;
        public int Count;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ChainSegment
    {
        public FVector2 Ghost1;
        public Segment Segment;
        public FVector2 Ghost2;
        public int ChainId;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MassData
    {
        public FP Mass;
        public FVector2 Center;
        public FP RotationalInertia;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Sweep
    {
        public FVector2 LocalCenter;
        public FVector2 C1;
        public FVector2 C2;
        public Rot Q1;
        public Rot Q2;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ShapeExtent
    {
        public FP MinExtent;
        public FP MaxExtent;
    }
}
