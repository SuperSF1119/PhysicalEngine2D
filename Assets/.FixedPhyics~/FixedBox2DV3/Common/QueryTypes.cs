using System;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    public struct QueryFilter
    {
        public ulong CategoryBits;
        public ulong MaskBits;

        public QueryFilter(ulong categoryBits, ulong maskBits)
        {
            CategoryBits = categoryBits;
            MaskBits = maskBits;
        }

        public static QueryFilter DefaultQueryFilter() => new(0x0001UL, ulong.MaxValue);
    }

    public delegate bool OverlapResultFcn(ShapeId shapeId, object context);

    public delegate FP CastResultFcn(ShapeId shapeId, FVector2 point, FVector2 normal, FP fraction, object context);

    public struct RayResult
    {
        public ShapeId ShapeId;
        public FVector2 Point;
        public FVector2 Normal;
        public FP Fraction;
        public bool Hit;
    }

    public delegate bool PreSolveFcn(ShapeId shapeIdA, ShapeId shapeIdB, ref Manifold manifold, object context);

    public delegate bool CustomFilterFcn(ShapeId shapeIdA, ShapeId shapeIdB, object context);
}
