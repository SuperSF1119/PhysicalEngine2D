using System;
using System.Runtime.InteropServices;

namespace FixedBox2DV3
{
    [StructLayout(LayoutKind.Explicit)]
    public struct BodyId : IEquatable<BodyId>
    {
        [FieldOffset(0)]
        public readonly ulong Value;

        [FieldOffset(0)]
        public readonly int Index1;

        [FieldOffset(4)]
        public readonly ushort World0;

        [FieldOffset(6)]
        public readonly ushort Revision;

        public static BodyId NullId = new();

        public bool IsNull => Index1 == 0;

        public bool IsNotNull => Index1 != 0;

        public BodyId(ulong value)
        {
            Index1 = 0;
            World0 = 0;
            Revision = 0;
            Value = value;
        }

        public BodyId(int index1, ushort world0, ushort revision)
        {
            Value = 0;
            Index1 = index1;
            World0 = world0;
            Revision = revision;
        }

        public bool Equals(BodyId other)
        {
            return Index1 == other.Index1
                && World0 == other.World0
                && Revision == other.Revision;
        }

        public override bool Equals(object obj)
        {
            return obj is BodyId other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Index1, World0, Revision);
        }

        public static bool operator ==(BodyId left, BodyId right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(BodyId left, BodyId right)
        {
            return !(left == right);
        }
    }
}
