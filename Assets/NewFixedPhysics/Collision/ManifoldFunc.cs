// ═══════════════════════════════════════════════════════════════════════════════
// ManifoldFunc.cs
// 计划归属: impl-m02 — M02 多边形碰撞 SAT+GJK (12 种碰撞对函数)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/ManifoldFunc.md
// 功能概述: 12 个碰撞对函数 + SAT/clipping 辅助函数:
//          基础碰撞: CC / CpC / PC (距离检测 + SAT 边分离)
//          委托碰撞: CpCp / SCp / PCp / SC / SP (转换为 Polygon 复用 CollidePolygons)
//          SAT 核心: PP (FindMaxSeparation + ClipPolygons)
//          ChainSegment: ChC / ChCp / ChP (Ghost Voronoi + GJK + SAT/Clip)
//          全方法 [BurstCompile] + [AggressiveInlining]。
//          行为参考: FixedBox2DV3/Collision/ManifoldFunc.cs (仅作行为对照, 按 M02 计划重新实现)。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Burst;

namespace CustomECS.Physics
{
    /// <summary>
    /// 碰撞流形生成函数集: 12 种形状对的 NarrowPhase 接触流形计算 (圆/胶囊/线段/多边形/链段)。
    /// <para>供 CollideDispatch 分发表调用, Burst 兼容。</para>
    /// </summary>
    [BurstCompile]
    public static class ManifoldFunc
    {
        /// <summary>
        /// 编码接触点特征 ID (顶点/边索引高位+低位打包为 ushort)。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ushort MakeId(int a, int b) => (ushort)(((byte)a << 8) | (byte)b);

        /// <summary>
        /// 将轴线段两顶点 + 半径转换为两顶点 «胖» 多边形, 以复用多边形 SAT/裁剪路径。
        /// </summary>
        private static Polygon MakeCapsule(FVector2 p1, FVector2 p2, FP radius)
        {
            Polygon shape = new();
            shape.Vertices[0] = p1;
            shape.Vertices[1] = p2;
            shape.Centroid = B2Math.Lerp(p1, p2, FP.Half);

            FVector2 d = B2Math.Sub(p2, p1);
            FVector2 axis = B2Math.Normalize(d);
            FVector2 normal = B2Math.RightPerp(axis);

            shape.Normals[0] = normal;
            shape.Normals[1] = B2Math.Neg(normal);
            shape.Count = 2;
            shape.Radius = radius;

            return shape;
        }

        /// <summary>
        /// 圆-圆碰撞流形: 中心连线法线 + 中点半径接触点。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Manifold CollideCircles(in Circle circleA, in Transform xfA, in Circle circleB, in Transform xfB)
        {
            Manifold manifold = new();

            Transform xf = B2Math.InvMulTransforms(xfA, xfB);

            FVector2 pointA = circleA.Center;
            FVector2 pointB = B2Math.TransformPoint(xf, circleB.Center);

            var (normal, distance) = B2Math.GetLengthAndNormalize(B2Math.Sub(pointB, pointA));

            FP radiusA = circleA.Radius;
            FP radiusB = circleB.Radius;

            FP separation = distance - radiusA - radiusB;
            if (separation > PhysicsConstants.SpeculativeDistance)
            {
                return manifold;
            }

            FVector2 cA = B2Math.MulAdd(pointA, radiusA, normal);
            FVector2 cB = B2Math.MulAdd(pointB, -radiusB, normal);
            FVector2 contactPointA = B2Math.Lerp(cA, cB, FP.Half);

            manifold.Normal = B2Math.RotateVector(xfA.Q, normal);
            ref ManifoldPoint mp = ref manifold.Point1;
            mp.AnchorA = B2Math.RotateVector(xfA.Q, contactPointA);
            mp.AnchorB = B2Math.Add(mp.AnchorA, B2Math.Sub(xfA.P, xfB.P));
            mp.Point = B2Math.Add(xfA.P, mp.AnchorA);
            mp.Separation = separation;
            mp.Id = 0;
            manifold.PointCount = 1;
            return manifold;
        }

        /// <summary>
        /// 胶囊-圆: 在 A 的轴线段上取最近点, 再按圆-圆方式构建流形。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Manifold CollideCapsuleAndCircle(in Capsule capsuleA, in Transform xfA, in Circle circleB, in Transform xfB)
        {
            Manifold manifold = new();

            Transform xf = B2Math.InvMulTransforms(xfA, xfB);

            FVector2 pB = B2Math.TransformPoint(xf, circleB.Center);

            FVector2 p1 = capsuleA.Center1;
            FVector2 p2 = capsuleA.Center2;

            FVector2 e = B2Math.Sub(p2, p1);

            FVector2 pA;
            FP s1 = B2Math.Dot(B2Math.Sub(pB, p1), e);
            FP s2 = B2Math.Dot(B2Math.Sub(p2, pB), e);
            if (s1 < FP.Zero)
            {
                pA = p1;
            }
            else if (s2 < FP.Zero)
            {
                pA = p2;
            }
            else
            {
                FP s = s1 / B2Math.Dot(e, e);
                pA = B2Math.MulAdd(p1, s, e);
            }

            var (normal, distance) = B2Math.GetLengthAndNormalize(B2Math.Sub(pB, pA));

            FP radiusA = capsuleA.Radius;
            FP radiusB = circleB.Radius;
            FP separation = distance - radiusA - radiusB;
            if (separation > PhysicsConstants.SpeculativeDistance)
            {
                return manifold;
            }

            FVector2 cA = B2Math.MulAdd(pA, radiusA, normal);
            FVector2 cB = B2Math.MulAdd(pB, -radiusB, normal);
            FVector2 contactPointA = B2Math.Lerp(cA, cB, FP.Half);

            manifold.Normal = B2Math.RotateVector(xfA.Q, normal);
            ref ManifoldPoint mp = ref manifold.Point1;
            mp.AnchorA = B2Math.RotateVector(xfA.Q, contactPointA);
            mp.AnchorB = B2Math.Add(mp.AnchorA, B2Math.Sub(xfA.P, xfB.P));
            mp.Point = B2Math.Add(xfA.P, mp.AnchorA);
            mp.Separation = separation;
            mp.Id = 0;
            manifold.PointCount = 1;
            return manifold;
        }

        /// <summary>
        /// 多边形-圆: SAT 找最深边/ Voronoi 顶点最近, 输出单点流形。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Manifold CollidePolygonAndCircle(in Polygon polygonA, in Transform xfA, in Circle circleB, in Transform xfB)
        {
            Manifold manifold = new();
            FP speculativeDistance = PhysicsConstants.SpeculativeDistance;

            Transform xf = B2Math.InvMulTransforms(xfA, xfB);

            FVector2 c = B2Math.TransformPoint(xf, circleB.Center);
            FP radiusA = polygonA.Radius;
            FP radiusB = circleB.Radius;
            FP radius = radiusA + radiusB;

            int normalIndex = 0;
            FP separation = -FP.MaxValue;
            int vertexCount = polygonA.Count;
            ref readonly var vertices = ref polygonA.Vertices;
            ref readonly var normals = ref polygonA.Normals;

            for (int i = 0; i < vertexCount; ++i)
            {
                FP s = B2Math.Dot(normals[i], B2Math.Sub(c, vertices[i]));
                if (s > separation)
                {
                    separation = s;
                    normalIndex = i;
                }
            }

            if (separation > radius + speculativeDistance)
            {
                return manifold;
            }

            int vertIndex1 = normalIndex;
            int vertIndex2 = vertIndex1 + 1 < vertexCount ? vertIndex1 + 1 : 0;
            FVector2 v1 = vertices[vertIndex1];
            FVector2 v2 = vertices[vertIndex2];

            FP u1 = B2Math.Dot(B2Math.Sub(c, v1), B2Math.Sub(v2, v1));
            FP u2 = B2Math.Dot(B2Math.Sub(c, v2), B2Math.Sub(v1, v2));

            if (u1 < FP.Zero && separation > FP.Epsilon)
            {
                FVector2 normal = B2Math.Normalize(B2Math.Sub(c, v1));
                separation = B2Math.Dot(B2Math.Sub(c, v1), normal);
                if (separation > radius + speculativeDistance)
                {
                    return manifold;
                }

                FVector2 cA = B2Math.MulAdd(v1, radiusA, normal);
                FVector2 cB = B2Math.MulSub(c, radiusB, normal);
                FVector2 contactPointA = B2Math.Lerp(cA, cB, FP.Half);

                manifold.Normal = B2Math.RotateVector(xfA.Q, normal);
                ref ManifoldPoint mp = ref manifold.Point1;
                mp.AnchorA = B2Math.RotateVector(xfA.Q, contactPointA);
                mp.AnchorB = B2Math.Add(mp.AnchorA, B2Math.Sub(xfA.P, xfB.P));
                mp.Point = B2Math.Add(xfA.P, mp.AnchorA);
                mp.Separation = B2Math.Dot(B2Math.Sub(cB, cA), normal);
                mp.Id = 0;
                manifold.PointCount = 1;
            }
            else if (u2 < FP.Zero && separation > FP.Epsilon)
            {
                FVector2 normal = B2Math.Normalize(B2Math.Sub(c, v2));
                separation = B2Math.Dot(B2Math.Sub(c, v2), normal);
                if (separation > radius + speculativeDistance)
                {
                    return manifold;
                }

                FVector2 cA = B2Math.MulAdd(v2, radiusA, normal);
                FVector2 cB = B2Math.MulSub(c, radiusB, normal);
                FVector2 contactPointA = B2Math.Lerp(cA, cB, FP.Half);

                manifold.Normal = B2Math.RotateVector(xfA.Q, normal);
                ref ManifoldPoint mp = ref manifold.Point1;
                mp.AnchorA = B2Math.RotateVector(xfA.Q, contactPointA);
                mp.AnchorB = B2Math.Add(mp.AnchorA, B2Math.Sub(xfA.P, xfB.P));
                mp.Point = B2Math.Add(xfA.P, mp.AnchorA);
                mp.Separation = B2Math.Dot(B2Math.Sub(cB, cA), normal);
                mp.Id = 0;
                manifold.PointCount = 1;
            }
            else
            {
                FVector2 normal = normals[normalIndex];
                manifold.Normal = B2Math.RotateVector(xfA.Q, normal);

                FVector2 cA = B2Math.MulAdd(c, radiusA - B2Math.Dot(B2Math.Sub(c, v1), normal), normal);

                FVector2 cB = B2Math.MulSub(c, radiusB, normal);

                FVector2 contactPointA = B2Math.Lerp(cA, cB, FP.Half);

                ref ManifoldPoint mp = ref manifold.Point1;
                mp.AnchorA = B2Math.RotateVector(xfA.Q, contactPointA);
                mp.AnchorB = B2Math.Add(mp.AnchorA, B2Math.Sub(xfA.P, xfB.P));
                mp.Point = B2Math.Add(xfA.P, mp.AnchorA);
                mp.Separation = separation - radius;
                mp.Id = 0;
                manifold.PointCount = 1;
            }

            return manifold;
        }

        /// <summary>
        /// 胶囊-胶囊: 转为两 2 顶点多边形后走 CollidePolygons。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Manifold CollideCapsules(in Capsule capsuleA, in Transform xfA, in Capsule capsuleB, in Transform xfB)
        {
            Polygon polyA = MakeCapsule(capsuleA.Center1, capsuleA.Center2, capsuleA.Radius);
            Polygon polyB = MakeCapsule(capsuleB.Center1, capsuleB.Center2, capsuleB.Radius);
            return CollidePolygons(polyA, xfA, polyB, xfB);
        }

        /// <summary>
        /// 线段-胶囊: 线段半径为 0 的胶囊与另一胶囊的多边形碰撞。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Manifold CollideSegmentAndCapsule(in Segment segmentA, in Transform xfA, in Capsule capsuleB, in Transform xfB)
        {
            Polygon polyA = MakeCapsule(segmentA.Point1, segmentA.Point2, FP.Zero);
            Polygon polyB = MakeCapsule(capsuleB.Center1, capsuleB.Center2, capsuleB.Radius);
            return CollidePolygons(polyA, xfA, polyB, xfB);
        }

        /// <summary>
        /// 多边形-胶囊: 将胶囊变为 2 顶点多边形后 SAT。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Manifold CollidePolygonAndCapsule(in Polygon polygonA, in Transform xfA, in Capsule capsuleB, in Transform xfB)
        {
            Polygon polyB = MakeCapsule(capsuleB.Center1, capsuleB.Center2, capsuleB.Radius);
            return CollidePolygons(polygonA, xfA, polyB, xfB);
        }

        /// <summary>
        /// 参考边与入射边的 Sutherland-Hodgman 裁剪, 生成最多两点流形 (局部空间)。
        /// </summary>
        private static Manifold ClipPolygons(in Polygon polyA, in Polygon polyB, int edgeA, int edgeB, bool flip)
        {
            Manifold manifold = new();

            int i11, i12, i21, i22;

            if (flip)
            {
                i11 = edgeB;
                i12 = edgeB + 1 < polyB.Count ? edgeB + 1 : 0;
                i21 = edgeA;
                i22 = edgeA + 1 < polyA.Count ? edgeA + 1 : 0;
            }
            else
            {
                i11 = edgeA;
                i12 = edgeA + 1 < polyA.Count ? edgeA + 1 : 0;
                i21 = edgeB;
                i22 = edgeB + 1 < polyB.Count ? edgeB + 1 : 0;
            }

            ref readonly Polygon poly1 = ref (flip ? ref polyB : ref polyA);
            ref readonly Polygon poly2 = ref (flip ? ref polyA : ref polyB);

            FVector2 normal = poly1.Normals[i11];

            FVector2 v11 = poly1.Vertices[i11];
            FVector2 v12 = poly1.Vertices[i12];

            FVector2 v21 = poly2.Vertices[i21];
            FVector2 v22 = poly2.Vertices[i22];

            FVector2 tangent = B2Math.CrossSV(FP.One, normal);

            FP lower1 = FP.Zero;
            FP upper1 = B2Math.Dot(B2Math.Sub(v12, v11), tangent);

            FP upper2 = B2Math.Dot(B2Math.Sub(v21, v11), tangent);
            FP lower2 = B2Math.Dot(B2Math.Sub(v22, v11), tangent);

            FVector2 vLower;
            if (lower2 < lower1 && upper2 - lower2 > FP.Epsilon)
            {
                vLower = B2Math.Lerp(v22, v21, (lower1 - lower2) / (upper2 - lower2));
            }
            else
            {
                vLower = v22;
            }

            FVector2 vUpper;
            if (upper2 > upper1 && upper2 - lower2 > FP.Epsilon)
            {
                vUpper = B2Math.Lerp(v22, v21, (upper1 - lower2) / (upper2 - lower2));
            }
            else
            {
                vUpper = v21;
            }

            FP separationLower = B2Math.Dot(B2Math.Sub(vLower, v11), normal);
            FP separationUpper = B2Math.Dot(B2Math.Sub(vUpper, v11), normal);

            FP r1 = poly1.Radius;
            FP r2 = poly2.Radius;

            vLower = B2Math.MulAdd(vLower, FP.Half * (r1 - r2 - separationLower), normal);
            vUpper = B2Math.MulAdd(vUpper, FP.Half * (r1 - r2 - separationUpper), normal);

            FP radius = r1 + r2;

            if (flip == false)
            {
                manifold.Normal = normal;

                {
                    ref ManifoldPoint cp = ref manifold.Point1;
                    cp.AnchorA = vLower;
                    cp.Separation = separationLower - radius;
                    cp.Id = MakeId(i11, i22);
                    manifold.PointCount += 1;
                }

                {
                    ref ManifoldPoint cp = ref manifold.Point2;
                    cp.AnchorA = vUpper;
                    cp.Separation = separationUpper - radius;
                    cp.Id = MakeId(i12, i21);
                    manifold.PointCount += 1;
                }
            }
            else
            {
                manifold.Normal = B2Math.Neg(normal);

                {
                    ref ManifoldPoint cp = ref manifold.Point1;
                    cp.AnchorA = vUpper;
                    cp.Separation = separationUpper - radius;
                    cp.Id = MakeId(i21, i12);
                    manifold.PointCount += 1;
                }

                {
                    ref ManifoldPoint cp = ref manifold.Point2;
                    cp.AnchorA = vLower;
                    cp.Separation = separationLower - radius;
                    cp.Id = MakeId(i22, i11);
                    manifold.PointCount += 1;
                }
            }

            return manifold;
        }

        /// <summary>
        /// 用 poly1 各边法线在 poly2 上取最小投影, 返回最大分离值及对应边索引 (SAT)。
        /// </summary>
        private static FP FindMaxSeparation(out int edgeIndex, ref Polygon poly1, ref Polygon poly2)
        {
            int count1 = poly1.Count;
            int count2 = poly2.Count;
            ref readonly var n1s = ref poly1.Normals;
            ref readonly var v1s = ref poly1.Vertices;
            ref readonly var v2s = ref poly2.Vertices;

            int bestIndex = 0;
            FP maxSeparation = -FP.MaxValue;
            for (int i = 0; i < count1; ++i)
            {
                FVector2 n = n1s[i];
                FVector2 v1 = v1s[i];

                FP si = FP.MaxValue;
                for (int j = 0; j < count2; ++j)
                {
                    FP sij = n.X * (v2s[j].X - v1.X) + n.Y * (v2s[j].Y - v1.Y);
                    if (sij < si)
                    {
                        si = sij;
                    }
                }

                if (si > maxSeparation)
                {
                    maxSeparation = si;
                    bestIndex = i;
                }
            }

            edgeIndex = bestIndex;
            return maxSeparation;
        }

        /// <summary>
        /// 多边形-多边形: SAT 选参考/入射边, 分离或重叠分支下顶点-顶点或边裁剪, 再变换到世界空间。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Manifold CollidePolygons(in Polygon polygonA, in Transform xfA, in Polygon polygonB, in Transform xfB)
        {
            FVector2 origin = polygonA.Vertices[0];

            Transform sfA = new(B2Math.Add(xfA.P, B2Math.RotateVector(xfA.Q, origin)), xfA.Q);
            Transform xf = B2Math.InvMulTransforms(sfA, xfB);

            Polygon localPolyA = new()
            {
                Count = polygonA.Count,
                Radius = polygonA.Radius
            };
            localPolyA.Vertices.V0 = FVector2.Zero;
            localPolyA.Normals.V0 = polygonA.Normals[0];
            for (int i = 1; i < localPolyA.Count; ++i)
            {
                localPolyA.Vertices[i] = B2Math.Sub(polygonA.Vertices[i], origin);
                localPolyA.Normals[i] = polygonA.Normals[i];
            }

            Polygon localPolyB = new()
            {
                Count = polygonB.Count,
                Radius = polygonB.Radius
            };
            for (int i = 0; i < localPolyB.Count; ++i)
            {
                localPolyB.Vertices[i] = B2Math.TransformPoint(xf, polygonB.Vertices[i]);
                localPolyB.Normals[i] = B2Math.RotateVector(xf.Q, polygonB.Normals[i]);
            }

            FP separationA = FindMaxSeparation(out var edgeA, ref localPolyA, ref localPolyB);
            FP separationB = FindMaxSeparation(out var edgeB, ref localPolyB, ref localPolyA);

            FP radius = localPolyA.Radius + localPolyB.Radius;

            if (separationA > PhysicsConstants.SpeculativeDistance + radius || separationB > PhysicsConstants.SpeculativeDistance + radius)
            {
                return new Manifold();
            }

            bool flip;
            if (separationA >= separationB)
            {
                flip = false;

                FVector2 searchDirection = localPolyA.Normals[edgeA];

                int count = localPolyB.Count;
                ref var normals = ref localPolyB.Normals;
                edgeB = 0;
                FP minDot = FP.MaxValue;
                for (int i = 0; i < count; ++i)
                {
                    FP dot = B2Math.Dot(searchDirection, normals[i]);
                    if (dot < minDot)
                    {
                        minDot = dot;
                        edgeB = i;
                    }
                }
            }
            else
            {
                flip = true;

                ref readonly FVector2 searchDirection = ref localPolyB.Normals[edgeB];

                int count = localPolyA.Count;
                ref var normals = ref localPolyA.Normals;
                edgeA = 0;
                FP minDot = FP.MaxValue;
                for (int i = 0; i < count; ++i)
                {
                    FP dot = B2Math.Dot(searchDirection, normals[i]);
                    if (dot < minDot)
                    {
                        minDot = dot;
                        edgeA = i;
                    }
                }
            }

            Manifold manifold = new();

            if (separationA > FP.EN1 * PhysicsConstants.LinearSlop || separationB > FP.EN1 * PhysicsConstants.LinearSlop)
            {
                int i11 = edgeA;
                int i12 = edgeA + 1 < localPolyA.Count ? edgeA + 1 : 0;
                int i21 = edgeB;
                int i22 = edgeB + 1 < localPolyB.Count ? edgeB + 1 : 0;

                FVector2 v11 = localPolyA.Vertices[i11];
                FVector2 v12 = localPolyA.Vertices[i12];
                FVector2 v21 = localPolyB.Vertices[i21];
                FVector2 v22 = localPolyB.Vertices[i22];

                SegmentDistanceResult result = DistanceFunc.SegmentDistance(v11, v12, v21, v22);

                if (result.Fraction1 == FP.Zero && result.Fraction2 == FP.Zero)
                {
                    FVector2 normal = B2Math.Sub(v21, v11);
                    FP distance = FP.Sqrt(result.DistanceSquared);
                    if (distance > PhysicsConstants.SpeculativeDistance + radius)
                    {
                        return manifold;
                    }

                    FP invDistance = FP.One / distance;
                    normal.X *= invDistance;
                    normal.Y *= invDistance;

                    FVector2 c1 = B2Math.MulAdd(v11, localPolyA.Radius, normal);
                    FVector2 c2 = B2Math.MulAdd(v21, -localPolyB.Radius, normal);

                    manifold.Normal = normal;
                    manifold.Point1.AnchorA = B2Math.Lerp(c1, c2, FP.Half);
                    manifold.Point1.Separation = distance - radius;
                    manifold.Point1.Id = MakeId(i11, i21);
                    manifold.PointCount = 1;
                }
                else if (result.Fraction1 == FP.Zero && result.Fraction2 == FP.One)
                {
                    FVector2 normal = B2Math.Sub(v22, v11);
                    FP distance = FP.Sqrt(result.DistanceSquared);
                    if (distance > PhysicsConstants.SpeculativeDistance + radius)
                    {
                        return manifold;
                    }

                    FP invDistance = FP.One / distance;
                    normal.X *= invDistance;
                    normal.Y *= invDistance;

                    FVector2 c1 = B2Math.MulAdd(v11, localPolyA.Radius, normal);
                    FVector2 c2 = B2Math.MulAdd(v22, -localPolyB.Radius, normal);

                    manifold.Normal = normal;
                    manifold.Point1.AnchorA = B2Math.Lerp(c1, c2, FP.Half);
                    manifold.Point1.Separation = distance - radius;
                    manifold.Point1.Id = MakeId(i11, i22);
                    manifold.PointCount = 1;
                }
                else if (result.Fraction1 == FP.One && result.Fraction2 == FP.Zero)
                {
                    FVector2 normal = B2Math.Sub(v21, v12);
                    FP distance = FP.Sqrt(result.DistanceSquared);
                    if (distance > PhysicsConstants.SpeculativeDistance + radius)
                    {
                        return manifold;
                    }

                    FP invDistance = FP.One / distance;
                    normal.X *= invDistance;
                    normal.Y *= invDistance;

                    FVector2 c1 = B2Math.MulAdd(v12, localPolyA.Radius, normal);
                    FVector2 c2 = B2Math.MulAdd(v21, -localPolyB.Radius, normal);

                    manifold.Normal = normal;
                    manifold.Point1.AnchorA = B2Math.Lerp(c1, c2, FP.Half);
                    manifold.Point1.Separation = distance - radius;
                    manifold.Point1.Id = MakeId(i12, i21);
                    manifold.PointCount = 1;
                }
                else if (result.Fraction1 == FP.One && result.Fraction2 == FP.One)
                {
                    FVector2 normal = B2Math.Sub(v22, v12);
                    FP distance = FP.Sqrt(result.DistanceSquared);
                    if (distance > PhysicsConstants.SpeculativeDistance + radius)
                    {
                        return manifold;
                    }

                    FP invDistance = FP.One / distance;
                    normal.X *= invDistance;
                    normal.Y *= invDistance;

                    FVector2 c1 = B2Math.MulAdd(v12, localPolyA.Radius, normal);
                    FVector2 c2 = B2Math.MulAdd(v22, -localPolyB.Radius, normal);

                    manifold.Normal = normal;
                    manifold.Point1.AnchorA = B2Math.Lerp(c1, c2, FP.Half);
                    manifold.Point1.Separation = distance - radius;
                    manifold.Point1.Id = MakeId(i12, i22);
                    manifold.PointCount = 1;
                }
                else
                {
                    manifold = ClipPolygons(localPolyA, localPolyB, edgeA, edgeB, flip);
                }
            }
            else
            {
                manifold = ClipPolygons(localPolyA, localPolyB, edgeA, edgeB, flip);
            }

            if (manifold.PointCount > 0)
            {
                manifold.Normal = B2Math.RotateVector(xfA.Q, manifold.Normal);
                manifold.Point1.AnchorA = B2Math.RotateVector(xfA.Q, B2Math.Add(manifold.Point1.AnchorA, origin));
                manifold.Point1.AnchorB = B2Math.Add(manifold.Point1.AnchorA, B2Math.Sub(xfA.P, xfB.P));
                manifold.Point1.Point = B2Math.Add(xfA.P, manifold.Point1.AnchorA);
                if (manifold.PointCount > 1)
                {
                    manifold.Point2.AnchorA = B2Math.RotateVector(xfA.Q, B2Math.Add(manifold.Point2.AnchorA, origin));
                    manifold.Point2.AnchorB = B2Math.Add(manifold.Point2.AnchorA, B2Math.Sub(xfA.P, xfB.P));
                    manifold.Point2.Point = B2Math.Add(xfA.P, manifold.Point2.AnchorA);
                }
            }

            return manifold;
        }

        /// <summary>
        /// 线段-圆: 退化为零半径胶囊对圆。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Manifold CollideSegmentAndCircle(in Segment segmentA, in Transform xfA, in Circle circleB, in Transform xfB)
        {
            Capsule capsuleA = new(segmentA.Point1, segmentA.Point2, FP.Zero);
            return CollideCapsuleAndCircle(capsuleA, xfA, circleB, xfB);
        }

        /// <summary>
        /// 线段-多边形: 线段视为 2 顶点多边形 (半径 0)。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Manifold CollideSegmentAndPolygon(in Segment segmentA, in Transform xfA, in Polygon polygonB, in Transform xfB)
        {
            Polygon polygonA = MakeCapsule(segmentA.Point1, segmentA.Point2, FP.Zero);
            return CollidePolygons(polygonA, xfA, polygonB, xfB);
        }

        /// <summary>
        /// 链段-圆: Ghost Voronoi 区域 + 最近点, 单侧碰撞剔除。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Manifold CollideChainSegmentAndCircle(
            in ChainSegment segmentA,
            in Transform xfA,
            in Circle circleB,
            in Transform xfB)
        {
            Manifold manifold = new();

            Transform xf = B2Math.InvMulTransforms(xfA, xfB);

            FVector2 pB = B2Math.TransformPoint(xf, circleB.Center);

            FVector2 p1 = segmentA.Segment.Point1;
            FVector2 p2 = segmentA.Segment.Point2;
            FVector2 e = B2Math.Sub(p2, p1);

            FP offset = B2Math.Dot(B2Math.RightPerp(e), B2Math.Sub(pB, p1));
            if (offset < FP.Zero)
            {
                return manifold;
            }

            FP u = B2Math.Dot(e, B2Math.Sub(p2, pB));
            FP v = B2Math.Dot(e, B2Math.Sub(pB, p1));

            FVector2 pA;

            if (v <= FP.Zero)
            {
                FVector2 prevEdge = B2Math.Sub(p1, segmentA.Ghost1);
                FP uPrev = B2Math.Dot(prevEdge, B2Math.Sub(pB, p1));
                if (uPrev <= FP.Zero)
                {
                    return manifold;
                }

                pA = p1;
            }
            else if (u <= FP.Zero)
            {
                FVector2 nextEdge = B2Math.Sub(segmentA.Ghost2, p2);
                FP vNext = B2Math.Dot(nextEdge, B2Math.Sub(pB, p2));

                if (vNext > FP.Zero)
                {
                    return manifold;
                }

                pA = p2;
            }
            else
            {
                FP ee = B2Math.Dot(e, e);
                pA = new FVector2(u * p1.X + v * p2.X, u * p1.Y + v * p2.Y);
                pA = ee > FP.Zero ? B2Math.MulSV(FP.One / ee, pA) : p1;
            }

            var (normal, distance) = B2Math.GetLengthAndNormalize(B2Math.Sub(pB, pA));

            FP radius = circleB.Radius;
            FP separation = distance - radius;
            if (separation > PhysicsConstants.SpeculativeDistance)
            {
                return manifold;
            }

            FVector2 cA = pA;
            FVector2 cB = B2Math.MulAdd(pB, -radius, normal);
            FVector2 contactPointA = B2Math.Lerp(cA, cB, FP.Half);

            manifold.Normal = B2Math.RotateVector(xfA.Q, normal);

            ref ManifoldPoint mp = ref manifold.Point1;
            mp.AnchorA = B2Math.RotateVector(xfA.Q, contactPointA);
            mp.AnchorB = B2Math.Add(mp.AnchorA, B2Math.Sub(xfA.P, xfB.P));
            mp.Point = B2Math.Add(xfA.P, mp.AnchorA);
            mp.Separation = separation;
            mp.Id = 0;
            manifold.PointCount = 1;
            return manifold;
        }

        /// <summary>
        /// 链段-胶囊: 将 B 变为 2 顶点多边形后委托 CollideChainSegmentAndPolygon。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Manifold CollideChainSegmentAndCapsule(
            in ChainSegment segmentA,
            in Transform xfA,
            in Capsule capsuleB,
            in Transform xfB,
            ref DistanceCache cache)
        {
            Polygon polyB = MakeCapsule(capsuleB.Center1, capsuleB.Center2, capsuleB.Radius);
            return CollideChainSegmentAndPolygon(segmentA, xfA, polyB, xfB, ref cache);
        }

        /// <summary>
        /// 两线段在公法线切向上的重叠区间裁剪, 生成双点流形 (链段/多边形 SAT 辅助)。
        /// </summary>
        private static Manifold ClipSegments(
            FVector2 a1,
            FVector2 a2,
            FVector2 b1,
            FVector2 b2,
            FVector2 normal,
            FP ra,
            FP rb,
            ushort id1,
            ushort id2)
        {
            Manifold manifold = new();

            FVector2 tangent = B2Math.LeftPerp(normal);

            FP lower1 = FP.Zero;
            FP upper1 = B2Math.Dot(B2Math.Sub(a2, a1), tangent);

            FP upper2 = B2Math.Dot(B2Math.Sub(b1, a1), tangent);
            FP lower2 = B2Math.Dot(B2Math.Sub(b2, a1), tangent);

            if (upper2 < lower1 || upper1 < lower2)
            {
                return manifold;
            }

            FVector2 vLower;
            if (lower2 < lower1 && upper2 - lower2 > FP.Epsilon)
            {
                vLower = B2Math.Lerp(b2, b1, (lower1 - lower2) / (upper2 - lower2));
            }
            else
            {
                vLower = b2;
            }

            FVector2 vUpper;
            if (upper2 > upper1 && upper2 - lower2 > FP.Epsilon)
            {
                vUpper = B2Math.Lerp(b2, b1, (upper1 - lower2) / (upper2 - lower2));
            }
            else
            {
                vUpper = b1;
            }

            FP separationLower = B2Math.Dot(B2Math.Sub(vLower, a1), normal);
            FP separationUpper = B2Math.Dot(B2Math.Sub(vUpper, a1), normal);

            vLower = B2Math.MulAdd(vLower, FP.Half * (ra - rb - separationLower), normal);
            vUpper = B2Math.MulAdd(vUpper, FP.Half * (ra - rb - separationUpper), normal);

            FP radius = ra + rb;

            manifold.Normal = normal;
            {
                ref ManifoldPoint cp = ref manifold.Point1;
                cp.AnchorA = vLower;
                cp.Separation = separationLower - radius;
                cp.Id = id1;
            }

            {
                ref ManifoldPoint cp = ref manifold.Point2;
                cp.AnchorA = vUpper;
                cp.Separation = separationUpper - radius;
                cp.Id = id2;
            }

            manifold.PointCount = 2;

            return manifold;
        }

        /// <summary>
        /// 链段接触法线在 Gauss 图上的分类 (跳过/采纳/凹角吸附)。
        /// </summary>
        private enum NormalType
        {
            NormalSkip,
            NormalAdmit,
            NormalSnap
        }

        /// <summary>
        /// 链段平滑参数: 邻接边方向、法线与端点凸性标志。
        /// </summary>
        public struct ChainSegmentParams
        {
            /// <summary>主边单位方向 (p1→p2)</summary>
            public FVector2 Edge1;

            /// <summary>前驱边外侧法线</summary>
            public FVector2 Normal0;

            /// <summary>后继边外侧法线</summary>
            public FVector2 Normal2;

            /// <summary>p1 处是否为凸铰链</summary>
            public bool Convex1;

            /// <summary>p2 处是否为凸铰链</summary>
            public bool Convex2;
        }

        /// <summary>
        /// 依据链段邻接几何与法线向量类型化接触法线 (幽灵碰撞抑制)。
        /// </summary>
        private static NormalType ClassifyNormal(ChainSegmentParams @params, FVector2 normal)
        {
            if (B2Math.Dot(normal, @params.Edge1) <= FP.Zero)
            {
                if (@params.Convex1)
                {
                    if (B2Math.Cross(normal, @params.Normal0) > FP.EN2)
                    {
                        return NormalType.NormalSkip;
                    }

                    return NormalType.NormalAdmit;
                }
                else
                {
                    return NormalType.NormalSnap;
                }
            }
            else
            {
                if (@params.Convex2)
                {
                    if (B2Math.Cross(@params.Normal2, normal) > FP.EN2)
                    {
                        return NormalType.NormalSkip;
                    }

                    return NormalType.NormalAdmit;
                }
                else
                {
                    return NormalType.NormalSnap;
                }
            }
        }

        /// <summary>
        /// 链段-多边形: GJK 距离 + SAT/法线分类 + 线段裁剪, 支持凹角与单侧剔除。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Manifold CollideChainSegmentAndPolygon(
            in ChainSegment segmentA,
            in Transform xfA,
            in Polygon polygonB,
            in Transform xfB,
            ref DistanceCache cache)
        {
            Manifold manifold = new();

            Transform xf = B2Math.InvMulTransforms(xfA, xfB);

            FVector2 centroidB = B2Math.TransformPoint(xf, polygonB.Centroid);
            FP radiusB = polygonB.Radius;

            FVector2 p1 = segmentA.Segment.Point1;
            FVector2 p2 = segmentA.Segment.Point2;

            FVector2 edge1 = B2Math.Normalize(B2Math.Sub(p2, p1));

            ChainSegmentParams smoothParams = new()
            {
                Edge1 = edge1
            };

            FVector2 edge0 = B2Math.Normalize(B2Math.Sub(p1, segmentA.Ghost1));
            smoothParams.Normal0 = B2Math.RightPerp(edge0);
            smoothParams.Convex1 = B2Math.Cross(edge0, edge1) >= FP.EN2;

            FVector2 edge2 = B2Math.Normalize(B2Math.Sub(segmentA.Ghost2, p2));
            smoothParams.Normal2 = B2Math.RightPerp(edge2);
            smoothParams.Convex2 = B2Math.Cross(edge1, edge2) >= FP.EN2;

            FVector2 normal1 = B2Math.RightPerp(edge1);
            bool behind1 = B2Math.Dot(normal1, B2Math.Sub(centroidB, p1)) < FP.Zero;
            bool behind0 = true;
            bool behind2 = true;
            if (smoothParams.Convex1)
            {
                behind0 = B2Math.Dot(smoothParams.Normal0, B2Math.Sub(centroidB, p1)) < FP.Zero;
            }

            if (smoothParams.Convex2)
            {
                behind2 = B2Math.Dot(smoothParams.Normal2, B2Math.Sub(centroidB, p2)) < FP.Zero;
            }

            if (behind1 && behind0 && behind2)
            {
                return manifold;
            }

            int count = polygonB.Count;
            FixedArray8<FVector2> vertices = new();
            FixedArray8<FVector2> normals = new();
            for (int i = 0; i < count; ++i)
            {
                vertices[i] = B2Math.TransformPoint(xf, polygonB.Vertices[i]);
                normals[i] = B2Math.RotateVector(xf.Q, polygonB.Normals[i]);
            }

            FixedArray8<FVector2> segmentPoints = new();
            segmentPoints[0] = segmentA.Segment.Point1;
            segmentPoints[1] = segmentA.Segment.Point2;

            DistanceInput input;
            input.ProxyA = DistanceFunc.MakeProxy(segmentPoints, 2, FP.Zero);
            input.ProxyB = DistanceFunc.MakeProxy(vertices, count, FP.Zero);
            input.TransformA = Transform.Identity;
            input.TransformB = Transform.Identity;
            input.UseRadii = false;

            DistanceOutput output = DistanceFunc.ShapeDistance(ref cache, input);

            if (output.Distance > radiusB + PhysicsConstants.SpeculativeDistance)
            {
                return manifold;
            }

            FVector2 n0 = smoothParams.Convex1 ? smoothParams.Normal0 : normal1;
            FVector2 n2 = smoothParams.Convex2 ? smoothParams.Normal2 : normal1;

            int incidentIndex = -1;
            int incidentNormal = -1;

            if (behind1 == false && output.Distance > FP.EN1 * PhysicsConstants.LinearSlop)
            {
                if (cache.Count == 1)
                {
                    FVector2 pA = output.PointA;
                    FVector2 pB = output.PointB;

                    FVector2 normal = B2Math.Normalize(B2Math.Sub(pB, pA));

                    NormalType type = ClassifyNormal(smoothParams, normal);
                    if (type == NormalType.NormalSkip)
                    {
                        return manifold;
                    }

                    if (type == NormalType.NormalAdmit)
                    {
                        manifold.Normal = B2Math.RotateVector(xfA.Q, normal);
                        ref ManifoldPoint cp = ref manifold.Point1;
                        cp.AnchorA = B2Math.RotateVector(xfA.Q, pA);
                        cp.AnchorB = B2Math.Add(cp.AnchorA, B2Math.Sub(xfA.P, xfB.P));
                        cp.Point = B2Math.Add(xfA.P, cp.AnchorA);
                        cp.Separation = output.Distance - radiusB;
                        cp.Id = MakeId(cache.IndexA[0], cache.IndexB[0]);
                        manifold.PointCount = 1;
                        return manifold;
                    }

                    incidentIndex = cache.IndexB[0];
                }
                else
                {

                    int ia1 = cache.IndexA[0];
                    int ia2 = cache.IndexA[1];
                    int ib1 = cache.IndexB[0];
                    int ib2 = cache.IndexB[1];

                    if (ia1 == ia2)
                    {

                        FVector2 normalB = B2Math.Sub(output.PointA, output.PointB);
                        FP dot1 = B2Math.Dot(normalB, normals[ib1]);
                        FP dot2 = B2Math.Dot(normalB, normals[ib2]);
                        int ib = dot1 > dot2 ? ib1 : ib2;

                        normalB = normals[ib];

                        NormalType type = ClassifyNormal(smoothParams, B2Math.Neg(normalB));
                        if (type == NormalType.NormalSkip)
                        {
                            return manifold;
                        }

                        if (type == NormalType.NormalAdmit)
                        {
                            ib1 = ib;
                            ib2 = ib < count - 1 ? ib + 1 : 0;

                            FVector2 b1 = vertices[ib1];
                            FVector2 b2 = vertices[ib2];

                            dot1 = B2Math.Dot(normalB, B2Math.Sub(p1, b1));
                            dot2 = B2Math.Dot(normalB, B2Math.Sub(p2, b1));

                            if (dot1 < dot2)
                            {
                                if (B2Math.Dot(n0, normalB) < B2Math.Dot(normal1, normalB))
                                {
                                    return manifold;
                                }
                            }
                            else
                            {
                                if (B2Math.Dot(n2, normalB) < B2Math.Dot(normal1, normalB))
                                {
                                    return manifold;
                                }
                            }

                            {
                                manifold = ClipSegments(b1, b2, p1, p2, normalB, radiusB, FP.Zero, MakeId(ib1, 1), MakeId(ib2, 0));
                                manifold.Normal = B2Math.RotateVector(xfA.Q, B2Math.Neg(normalB));
                                manifold.Point1.AnchorA = B2Math.RotateVector(xfA.Q, manifold.Point1.AnchorA);
                                manifold.Point2.AnchorA = B2Math.RotateVector(xfA.Q, manifold.Point2.AnchorA);
                                FVector2 pAB = B2Math.Sub(xfA.P, xfB.P);
                                manifold.Point1.AnchorB = B2Math.Add(manifold.Point1.AnchorA, pAB);
                                manifold.Point2.AnchorB = B2Math.Add(manifold.Point2.AnchorA, pAB);
                                manifold.Point1.Point = B2Math.Add(xfA.P, manifold.Point1.AnchorA);
                                manifold.Point2.Point = B2Math.Add(xfA.P, manifold.Point2.AnchorA);
                                return manifold;
                            }
                        }

                        incidentNormal = ib;
                    }
                    else
                    {
                        FP dot1 = B2Math.Dot(normal1, B2Math.Sub(vertices[ib1], p1));
                        FP dot2 = B2Math.Dot(normal1, B2Math.Sub(vertices[ib2], p2));
                        incidentIndex = dot1 < dot2 ? ib1 : ib2;
                    }
                }
            }
            else
            {
                FP edgeSeparation = FP.MaxValue;

                for (int i = 0; i < count; ++i)
                {
                    FP s = B2Math.Dot(normal1, B2Math.Sub(vertices[i], p1));
                    if (s < edgeSeparation)
                    {
                        edgeSeparation = s;
                        incidentIndex = i;
                    }
                }

                if (smoothParams.Convex1)
                {
                    FP s0 = FP.MaxValue;

                    for (int i = 0; i < count; ++i)
                    {
                        FP s = B2Math.Dot(smoothParams.Normal0, B2Math.Sub(vertices[i], p1));
                        if (s < s0)
                        {
                            s0 = s;
                        }
                    }

                    if (s0 > edgeSeparation)
                    {
                        edgeSeparation = s0;
                        incidentIndex = -1;
                    }
                }

                if (smoothParams.Convex2)
                {
                    FP s2 = FP.MaxValue;

                    for (int i = 0; i < count; ++i)
                    {
                        FP s = B2Math.Dot(smoothParams.Normal2, B2Math.Sub(vertices[i], p2));
                        if (s < s2)
                        {
                            s2 = s;
                        }
                    }

                    if (s2 > edgeSeparation)
                    {
                        edgeSeparation = s2;
                        incidentIndex = -1;
                    }
                }

                FP polygonSeparation = -FP.MaxValue;
                int referenceIndex = -1;

                for (int i = 0; i < count; ++i)
                {
                    FVector2 n = normals[i];

                    NormalType type = ClassifyNormal(smoothParams, B2Math.Neg(n));
                    if (type != NormalType.NormalAdmit)
                    {
                        continue;
                    }

                    FVector2 p = vertices[i];
                    FP s = FP.Min(B2Math.Dot(n, B2Math.Sub(p2, p)), B2Math.Dot(n, B2Math.Sub(p1, p)));

                    if (s > polygonSeparation)
                    {
                        polygonSeparation = s;
                        referenceIndex = i;
                    }
                }

                if (polygonSeparation > edgeSeparation)
                {
                    int ia1 = referenceIndex;
                    int ia2 = ia1 < count - 1 ? ia1 + 1 : 0;
                    FVector2 a1 = vertices[ia1];
                    FVector2 a2 = vertices[ia2];

                    FVector2 n = normals[ia1];

                    FP dot1 = B2Math.Dot(n, B2Math.Sub(p1, a1));
                    FP dot2 = B2Math.Dot(n, B2Math.Sub(p2, a1));

                    if (dot1 < dot2)
                    {
                        if (B2Math.Dot(n0, n) < B2Math.Dot(normal1, n))
                        {
                            return manifold;
                        }
                    }
                    else
                    {
                        if (B2Math.Dot(n2, n) < B2Math.Dot(normal1, n))
                        {
                            return manifold;
                        }
                    }

                    manifold = ClipSegments(a1, a2, p1, p2, normals[ia1], radiusB, FP.Zero, MakeId(ia1, 1), MakeId(ia2, 0));
                    manifold.Normal = B2Math.RotateVector(xfA.Q, B2Math.Neg(normals[ia1]));
                    manifold.Point1.AnchorA = B2Math.RotateVector(xfA.Q, manifold.Point1.AnchorA);
                    manifold.Point2.AnchorA = B2Math.RotateVector(xfA.Q, manifold.Point2.AnchorA);
                    FVector2 pAB = B2Math.Sub(xfA.P, xfB.P);
                    manifold.Point1.AnchorB = B2Math.Add(manifold.Point1.AnchorA, pAB);
                    manifold.Point2.AnchorB = B2Math.Add(manifold.Point2.AnchorA, pAB);
                    manifold.Point1.Point = B2Math.Add(xfA.P, manifold.Point1.AnchorA);
                    manifold.Point2.Point = B2Math.Add(xfA.P, manifold.Point2.AnchorA);
                    return manifold;
                }

                if (incidentIndex == -1)
                {
                    return manifold;
                }
            }


            {
                FVector2 b1, b2;
                int ib1, ib2;

                if (incidentNormal != -1)
                {
                    ib1 = incidentNormal;
                    ib2 = ib1 < count - 1 ? ib1 + 1 : 0;
                    b1 = vertices[ib1];
                    b2 = vertices[ib2];
                }
                else
                {
                    int i2 = incidentIndex;
                    int i1 = i2 > 0 ? i2 - 1 : count - 1;
                    FP d1 = B2Math.Dot(normal1, normals[i1]);
                    FP d2 = B2Math.Dot(normal1, normals[i2]);
                    if (d1 < d2)
                    {
                        ib1 = i1;
                        ib2 = i2;
                        b1 = vertices[ib1];
                        b2 = vertices[ib2];
                    }
                    else
                    {
                        ib1 = i2;
                        ib2 = i2 < count - 1 ? i2 + 1 : 0;
                        b1 = vertices[ib1];
                        b2 = vertices[ib2];
                    }
                }

                manifold = ClipSegments(p1, p2, b1, b2, normal1, FP.Zero, radiusB, MakeId(0, ib2), MakeId(1, ib1));
                manifold.Normal = B2Math.RotateVector(xfA.Q, manifold.Normal);
                manifold.Point1.AnchorA = B2Math.RotateVector(xfA.Q, manifold.Point1.AnchorA);
                manifold.Point2.AnchorA = B2Math.RotateVector(xfA.Q, manifold.Point2.AnchorA);
                FVector2 pAB = B2Math.Sub(xfA.P, xfB.P);
                manifold.Point1.AnchorB = B2Math.Add(manifold.Point1.AnchorA, pAB);
                manifold.Point2.AnchorB = B2Math.Add(manifold.Point2.AnchorA, pAB);
                manifold.Point1.Point = B2Math.Add(xfA.P, manifold.Point1.AnchorA);
                manifold.Point2.Point = B2Math.Add(xfA.P, manifold.Point2.AnchorA);

                return manifold;
            }
        }
    }
}
