using System.Runtime.CompilerServices;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    /// <summary>
    /// Box2D v3 style static math utilities using FP fixed-point numbers.
    /// </summary>
    public static class B2Math
    {
        public static readonly FP Pi = FP.Pi;
        public static readonly FP FPEpsilon = FP.Epsilon;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Dot(FVector2 a, FVector2 b)
        {
            return a.X * b.X + a.Y * b.Y;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Cross(FVector2 a, FVector2 b)
        {
            return a.X * b.Y - a.Y * b.X;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 CrossVS(FVector2 v, FP s)
        {
            return new FVector2(s * v.Y, -s * v.X);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 CrossSV(FP s, FVector2 v)
        {
            return new FVector2(-s * v.Y, s * v.X);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 LeftPerp(FVector2 v)
        {
            return new FVector2(-v.Y, v.X);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 RightPerp(FVector2 v)
        {
            return new FVector2(v.Y, -v.X);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Add(FVector2 a, FVector2 b)
        {
            return new FVector2(a.X + b.X, a.Y + b.Y);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Sub(FVector2 a, FVector2 b)
        {
            return new FVector2(a.X - b.X, a.Y - b.Y);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Neg(FVector2 a)
        {
            return new FVector2(-a.X, -a.Y);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Lerp(FVector2 a, FVector2 b, FP t)
        {
            var omt = FP.One - t;
            return new FVector2(omt * a.X + t * b.X, omt * a.Y + t * b.Y);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Mul(FVector2 a, FVector2 b)
        {
            return new FVector2(a.X * b.X, a.Y * b.Y);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 MulSV(FP s, FVector2 v)
        {
            return new FVector2(s * v.X, s * v.Y);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 MulAdd(FVector2 a, FP s, FVector2 b)
        {
            return new FVector2(a.X + s * b.X, a.Y + s * b.Y);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 MulSub(FVector2 a, FP s, FVector2 b)
        {
            return new FVector2(a.X - s * b.X, a.Y - s * b.Y);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Abs(FVector2 a)
        {
            return new FVector2(FP.Abs(a.X), FP.Abs(a.Y));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Min(FVector2 a, FVector2 b)
        {
            return new FVector2(FP.Min(a.X, b.X), FP.Min(a.Y, b.Y));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Max(FVector2 a, FVector2 b)
        {
            return new FVector2(FP.Max(a.X, b.X), FP.Max(a.Y, b.Y));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Clamp(FVector2 v, FVector2 a, FVector2 b)
        {
            return new FVector2(
                FP.Min(FP.Max(v.X, a.X), b.X),
                FP.Min(FP.Max(v.Y, a.Y), b.Y));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Distance(FVector2 a, FVector2 b)
        {
            FP dx = b.X - a.X;
            FP dy = b.Y - a.Y;
            return FP.Sqrt(dx * dx + dy * dy);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP LengthSquared(FVector2 v)
        {
            return v.X * v.X + v.Y * v.Y;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP DistanceSquared(FVector2 a, FVector2 b)
        {
            FP dx = b.X - a.X;
            FP dy = b.Y - a.Y;
            return dx * dx + dy * dy;
        }

        public static Rot MakeRot(FP angle)
        {
            return new Rot(FP.Cos(angle), FP.Sin(angle));
        }

        public static Rot NormalizeRot(Rot q)
        {
            FP mag = FP.Sqrt(q.S * q.S + q.C * q.C);
            FP invMag = mag > FP.Zero ? FP.One / mag : FP.Zero;
            return new Rot(q.C * invMag, q.S * invMag);
        }

        public static Rot IntegrateRotation(Rot q1, FP deltaAngle)
        {
            Rot q2 = new(q1.C - deltaAngle * q1.S, q1.S + deltaAngle * q1.C);
            FP mag = FP.Sqrt(q2.S * q2.S + q2.C * q2.C);
            FP invMag = mag > FP.Zero ? FP.One / mag : FP.Zero;
            return new Rot(q2.C * invMag, q2.S * invMag);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Rot NLerp(Rot q1, Rot q2, FP t)
        {
            FP omt = FP.One - t;
            Rot q = new(omt * q1.C + t * q2.C, omt * q1.S + t * q2.S);
            return NormalizeRot(q);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP ComputeAngularVelocity(Rot q1, Rot q2, FP inv_h)
        {
            return inv_h * (q2.S * q1.C - q2.C * q1.S);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Rot MulRot(Rot q, Rot r)
        {
            return new Rot(q.C * r.C - q.S * r.S, q.S * r.C + q.C * r.S);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Rot InvMulRot(Rot q, Rot r)
        {
            return new Rot(q.C * r.C + q.S * r.S, q.C * r.S - q.S * r.C);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP RelativeAngle(Rot b, Rot a)
        {
            FP s = b.S * a.C - b.C * a.S;
            FP c = b.C * a.C + b.S * a.S;
            return FP.Atan2(s, c);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP UnwindAngle(FP angle)
        {
            if (angle < -Pi)
            {
                return angle + FP.PiTimes2;
            }
            if (angle > Pi)
            {
                return angle - FP.PiTimes2;
            }
            return angle;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 RotateVector(Rot q, FVector2 v)
        {
            return new FVector2(q.C * v.X - q.S * v.Y, q.S * v.X + q.C * v.Y);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 InvRotateVector(Rot q, FVector2 v)
        {
            return new FVector2(q.C * v.X + q.S * v.Y, -q.S * v.X + q.C * v.Y);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 TransformPoint(in Transform xf, FVector2 p)
        {
            FP x = (xf.Q.C * p.X - xf.Q.S * p.Y) + xf.P.X;
            FP y = (xf.Q.S * p.X + xf.Q.C * p.Y) + xf.P.Y;
            return new FVector2(x, y);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 InvTransformPoint(in Transform xf, FVector2 p)
        {
            FP vx = p.X - xf.P.X;
            FP vy = p.Y - xf.P.Y;
            return new FVector2(xf.Q.C * vx + xf.Q.S * vy, -xf.Q.S * vx + xf.Q.C * vy);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Transform MulTransforms(in Transform A, in Transform B)
        {
            Transform C;
            C.Q = MulRot(A.Q, B.Q);
            C.P = Add(RotateVector(A.Q, B.P), A.P);
            return C;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Transform InvMulTransforms(in Transform A, in Transform B)
        {
            Transform C;
            C.Q = InvMulRot(A.Q, B.Q);
            C.P = InvRotateVector(A.Q, Sub(B.P, A.P));
            return C;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Atan2(FP y, FP x)
        {
            return FP.Atan2(y, x);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Vec2_IsValid(FVector2 v)
        {
            return v.X != FP.MaxValue && v.X != FP.MinValue
                && v.Y != FP.MaxValue && v.Y != FP.MinValue;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static (FVector2 Normal, FP Length) GetLengthAndNormalize(FVector2 v)
        {
            FP length = FP.Sqrt(v.X * v.X + v.Y * v.Y);
            if (length < FP.Epsilon)
            {
                return (FVector2.Zero, length);
            }
            FP invLen = FP.One / length;
            return (new FVector2(v.X * invLen, v.Y * invLen), length);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Normalize(FVector2 v)
        {
            FP length = FP.Sqrt(v.X * v.X + v.Y * v.Y);
            if (length < FP.Epsilon)
            {
                return FVector2.Zero;
            }
            FP invLen = FP.One / length;
            return new FVector2(v.X * invLen, v.Y * invLen);
        }

        /// <summary>
        /// 2x2 matrix in column-major order (Cx = column 0, Cy = column 1).
        /// </summary>
        public struct Mat22
        {
            public FVector2 Cx;
            public FVector2 Cy;

            public Mat22(FVector2 cx, FVector2 cy)
            {
                Cx = cx;
                Cy = cy;
            }
        }

        /// <summary>
        /// Multiply 2x2 matrix times 2D vector.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 MulMV(Mat22 A, FVector2 v)
        {
            return new FVector2(
                A.Cx.X * v.X + A.Cy.X * v.Y,
                A.Cx.Y * v.X + A.Cy.Y * v.Y);
        }

        /// <summary>
        /// Multiply Matrix2x2 (column-major) times 2D vector.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 MulMV(Box2DSharp.Common.Matrix2x2 A, FVector2 v)
        {
            return new FVector2(
                A.Ex.X * v.X + A.Ey.X * v.Y,
                A.Ex.Y * v.X + A.Ey.Y * v.Y);
        }

        /// <summary>
        /// Get inverse of 2x2 matrix.
        /// </summary>
        public static Mat22 GetInverse22(Mat22 A)
        {
            FP a = A.Cx.X, b = A.Cy.X, c = A.Cx.Y, d = A.Cy.Y;
            FP det = a * d - b * c;
            if (det != FP.Zero)
            {
                det = FP.One / det;
            }

            return new Mat22(
                new FVector2(det * d, -det * c),
                new FVector2(-det * b, det * a));
        }

        /// <summary>
        /// Solve A * x = b for 2x2 system.
        /// </summary>
        public static FVector2 Solve22(Mat22 A, FVector2 b)
        {
            FP a11 = A.Cx.X, a12 = A.Cy.X, a21 = A.Cx.Y, a22 = A.Cy.Y;
            FP det = a11 * a22 - a12 * a21;
            if (det != FP.Zero)
            {
                det = FP.One / det;
            }

            return new FVector2(
                det * (a22 * b.X - a12 * b.Y),
                det * (a11 * b.Y - a21 * b.X));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsValid(FP value)
        {
            return value != FP.MaxValue && value != FP.MinValue;
        }
    }
}
