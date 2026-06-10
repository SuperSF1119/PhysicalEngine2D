using System.Runtime.InteropServices;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    [StructLayout(LayoutKind.Explicit)]
    public struct UnionShape
    {
        [FieldOffset(0)]
        public Capsule Capsule;

        [FieldOffset(0)]
        public Circle Circle;

        [FieldOffset(0)]
        public Polygon Polygon;

        [FieldOffset(0)]
        public Segment Segment;

        [FieldOffset(0)]
        public ChainSegment ChainSegment;
    }
}
