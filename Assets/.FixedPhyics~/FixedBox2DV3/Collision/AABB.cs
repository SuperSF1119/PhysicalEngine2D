using Box2DSharp.Common;

namespace FixedBox2DV3
{
    /// <summary>
    /// v3-style axis-aligned bounding box using FP fixed-point math
    /// </summary>
    public struct AABB
    {
        public FVector2 LowerBound;
        public FVector2 UpperBound;

        public AABB(FVector2 lowerBound, FVector2 upperBound)
        {
            LowerBound = lowerBound;
            UpperBound = upperBound;
        }

        public AABB(FP lowerX, FP lowerY, FP upperX, FP upperY)
        {
            LowerBound = new FVector2(lowerX, lowerY);
            UpperBound = new FVector2(upperX, upperY);
        }

        public bool IsValid
        {
            get
            {
                var d = B2Math.Sub(UpperBound, LowerBound);
                var valid = d.X >= FP.Zero && d.Y >= FP.Zero;
                valid = valid && B2Math.Vec2_IsValid(LowerBound) && B2Math.Vec2_IsValid(UpperBound);
                return valid;
            }
        }

        public FP Perimeter => (FP)2 * (UpperBound.X - LowerBound.X + UpperBound.Y - LowerBound.Y);

        public CastOutput RayCast(FVector2 p1, FVector2 p2)
        {
            CastOutput output = new();

            var tmin = -FP.MaxValue;
            var tmax = FP.MaxValue;

            FVector2 p = p1;
            FVector2 d = B2Math.Sub(p2, p1);
            FVector2 absD = B2Math.Abs(d);

            FVector2 normal = FVector2.Zero;

            if (FP.Abs(absD.X) < FP.Epsilon)
            {
                if (p.X < LowerBound.X || UpperBound.X < p.X)
                    return output;
            }
            else
            {
                FP inv_d = FP.One / d.X;
                FP t1 = (LowerBound.X - p.X) * inv_d;
                FP t2 = (UpperBound.X - p.X) * inv_d;
                FP s = -(FP)1;

                if (t1 > t2)
                {
                    (t1, t2) = (t2, t1);
                    s = FP.One;
                }

                if (t1 > tmin)
                {
                    normal.Y = FP.Zero;
                    normal.X = s;
                    tmin = t1;
                }

                tmax = FP.Min(tmax, t2);
                if (tmin > tmax)
                    return output;
            }

            if (FP.Abs(absD.Y) < FP.Epsilon)
            {
                if (p.Y < LowerBound.Y || UpperBound.Y < p.Y)
                    return output;
            }
            else
            {
                FP inv_d = FP.One / d.Y;
                FP t1 = (LowerBound.Y - p.Y) * inv_d;
                FP t2 = (UpperBound.Y - p.Y) * inv_d;
                FP s = -(FP)1;

                if (t1 > t2)
                {
                    (t1, t2) = (t2, t1);
                    s = FP.One;
                }

                if (t1 > tmin)
                {
                    normal.X = FP.Zero;
                    normal.Y = s;
                    tmin = t1;
                }

                tmax = FP.Min(tmax, t2);
                if (tmin > tmax)
                    return output;
            }

            if (tmin < FP.Zero || tmin > FP.One)
                return output;

            output.Fraction = tmin;
            output.Normal = normal;
            output.Point = B2Math.Lerp(p1, p2, tmin);
            output.Hit = true;
            return output;
        }

        public static bool EnlargeAABB(ref AABB a, ref AABB b)
        {
            var changed = false;
            if (b.LowerBound.X < a.LowerBound.X) { a.LowerBound.X = b.LowerBound.X; changed = true; }
            if (b.LowerBound.Y < a.LowerBound.Y) { a.LowerBound.Y = b.LowerBound.Y; changed = true; }
            if (a.UpperBound.X < b.UpperBound.X) { a.UpperBound.X = b.UpperBound.X; changed = true; }
            if (a.UpperBound.Y < b.UpperBound.Y) { a.UpperBound.Y = b.UpperBound.Y; changed = true; }
            return changed;
        }

        public static AABB Union(in AABB a, in AABB b)
        {
            return new AABB(B2Math.Min(a.LowerBound, b.LowerBound), B2Math.Max(a.UpperBound, b.UpperBound));
        }

        public static bool Overlaps(in AABB a, in AABB b)
        {
            if (b.LowerBound.X - a.UpperBound.X > FP.Zero || b.LowerBound.Y - a.UpperBound.Y > FP.Zero
                || a.LowerBound.X - b.UpperBound.X > FP.Zero || a.LowerBound.Y - b.UpperBound.Y > FP.Zero)
            {
                return false;
            }
            return true;
        }

        public static bool Contains(in AABB a, in AABB b)
        {
            return a.LowerBound.X <= b.LowerBound.X
                && a.LowerBound.Y <= b.LowerBound.Y
                && b.UpperBound.X <= a.UpperBound.X
                && b.UpperBound.Y <= a.UpperBound.Y;
        }

        public static FVector2 Center(in AABB a)
        {
            return new FVector2((a.LowerBound.X + a.UpperBound.X) / 2, (a.LowerBound.Y + a.UpperBound.Y) / 2);
        }

        public static FVector2 Extents(in AABB a)
        {
            return new FVector2((a.UpperBound.X - a.LowerBound.X) / 2, (a.UpperBound.Y - a.LowerBound.Y) / 2);
        }

        public override string ToString()
        {
            return $"({LowerBound},{UpperBound})";
        }
    }

    public struct CastOutput
    {
        public FVector2 Normal;
        public FVector2 Point;
        public FP Fraction;
        public int Iterations;
        public bool Hit;
    }
}
