# Collision Geometry Comparison: Box2D (v2/FP) vs Box2DSharp (v3/float)

This document compares collision geometry code between:
- **Box2D** (v2): `Box2D/src/Collision/` — uses FP fixed-point (`FVector2`, `FP`)
- **Box2DSharp** (v3): `Box2DSharp/src/Collision/` — uses float (`Vec2`, `float`)

---

## 1. Collision Algorithms

### 1.1 GJK Distance Algorithm

| Aspect | Box2D (v2) | Box2DSharp (v3) | Match |
|--------|------------|----------------|-------|
| **Entry point** | `DistanceAlgorithm.Distance()` | `DistanceFunc.ShapeDistance()` | Same algorithm |
| **Main loop** | maxIters=20, duplicate check, simplex solve | k_maxIters=20, duplicate check, simplex solve | **Algorithmically identical** |
| **Cache** | `SimplexCache` (IndexA, IndexB, Metric) | `DistanceCache` (same structure) | Same |
| **Radii handling** | Apply radii after distance; overlap → midpoint | Same logic | **Identical** |
| **Support** | `proxyA.GetSupport()`, `proxyB.GetSupport()` | `FindSupport(proxyA, ...)`, `FindSupport(proxyB, ...)` | Same (FP vs float) |

**Verdict:** `DistanceAlgorithm.Distance` and `DistanceFunc.ShapeDistance` are **algorithmically identical** — only FP vs float difference.

---

### 1.2 Simplex Solve 2 & 3 (Barycentric)

| Function | Box2D | Box2DSharp | Match |
|----------|-------|------------|-------|
| **Solve2** | `Simplex.Solve2()` | `DistanceFunc.SolveSimplex2()` | **Identical** — same formulas (d12_1, d12_2, inv_d12, etc.) |
| **Solve3** | `Simplex.Solve3()` | `DistanceFunc.SolveSimplex3()` | **Identical** — same edge/triangle checks (e12, e13, e23, d123_1/2/3) |

**Verdict:** `Solve2` and `Solve3` are **structurally identical** — same math, FP vs float.

---

### 1.3 Shape Cast (GJK-raycast)

| Aspect | Box2D | Box2DSharp | Match |
|--------|-------|------------|-------|
| **Entry point** | `DistanceAlgorithm.ShapeCast()` | `DistanceFunc.ShapeCast()` | Same algorithm |
| **Sigma** | `FMath.Max(Settings.PolygonRadius, radius - Settings.PolygonRadius)` | `Math.Max(linearSlop, radius - linearSlop)` | Same |
| **Loop** | Support in -v, intersect ray with plane, simplex solve | Same | **Identical** |
| **Output** | Point, Normal, Lambda | Point, Normal, Fraction | Same semantics |

**Verdict:** **Algorithmically identical** — only FP vs float.

---

### 1.4 Circle-Circle Collision

| Aspect | Box2D | Box2DSharp | Match |
|--------|-------|------------|-------|
| **Entry point** | `CollisionUtils.CollideCircles()` | **Not present** | — |
| **Logic** | distSqr > radius² → no contact; ManifoldType.Circles | **No dedicated manifold collision** | — |

**Verdict:** Box2D has explicit `CollideCircles()`; Box2DSharp has **no equivalent** — it uses GJK/distance for all shapes.

---

### 1.5 Polygon-Polygon (SAT) Collision

| Aspect | Box2D | Box2DSharp | Match |
|--------|-------|------------|-------|
| **Entry point** | `CollisionUtils.CollidePolygons()` | **Not present** | — |
| **FindMaxSeparation** | `FindMaxSeparation()` | — | — |
| **FindIncidentEdge** | `FindIncidentEdge()` | — | — |
| **ClipSegmentToLine** | `ClipSegmentToLine()` | **Not present** | — |
| **Manifold** | Clip, flip features, build manifold | — | — |

**Verdict:** Box2D has full SAT polygon-polygon collision; Box2DSharp has **no SAT polygon-polygon** — only GJK.

---

### 1.6 Edge-Polygon Collision

| Aspect | Box2D | Box2DSharp | Match |
|--------|-------|------------|-------|
| **Entry point** | `CollisionUtils.CollideEdgeAndPolygon()` | **Not present** | — |
| **EPAxis** | `ComputeEdgeSeparation`, `ComputePolygonSeparation` | — | — |
| **Ghost collisions** | Hysteresis, Gauss Map, skip/snap regions | — | — |

**Verdict:** Box2D has full edge-polygon; Box2DSharp has **no equivalent**.

---

### 1.7 Edge-Circle Collision

| Aspect | Box2D | Box2DSharp | Match |
|--------|-------|------------|-------|
| **Entry point** | `CollisionUtils.CollideEdgeAndCircle()` | **Not present** | — |
| **Logic** | Barycentric regions, one-sided edges | — | — |

**Verdict:** Box2D has full edge-circle; Box2DSharp has **no equivalent**.

---

### 1.8 Polygon-Circle Collision

| Aspect | Box2D | Box2DSharp | Match |
|--------|-------|------------|-------|
| **Entry point** | `CollisionUtils.CollidePolygonAndCircle()` | **Not present** | — |
| **Logic** | Min separating edge, barycentric | — | — |

**Verdict:** Box2D has full polygon-circle; Box2DSharp has **no equivalent**.

---

### 1.9 Generic Overlap Test

| Aspect | Box2D | Box2DSharp | Match |
|--------|-------|------------|-------|
| **Entry point** | `CollisionUtils.TestOverlap(shapeA, indexA, shapeB, indexB, ...)` | Uses `DistanceFunc.ShapeDistance` + distance < epsilon | Same concept |
| **Logic** | Distance < 10*Epsilon | Distance < epsilon | Same idea |

---

## 2. AABB Struct and Operations

| Member | Box2D | Box2DSharp | Match |
|--------|-------|------------|-------|
| **LowerBound** | FVector2 | Vec2 | Same |
| **UpperBound** | FVector2 | Vec2 | Same |
| **IsValid** | `IsValid()` method | `IsValid` property (+ Vec2_IsValid) | Same logic |
| **GetCenter** | `GetCenter()` | — | Box2DSharp: `B2Math.AABB_Center()` |
| **GetExtents** | `GetExtents()` | — | Box2DSharp: `B2Math.AABB_Extents()` |
| **Perimeter** | `GetPerimeter()` | `Perimeter` property | Same formula (2*(wx+wy)) |
| **RayCast** | `RayCast(out output, in input)` | `RayCast(p1, p2)` → CastOutput | **Same algorithm** (Real-time Collision Detection p179) |
| **Combine** | `Combine(in left, in right, out aabb)` | — | Box2DSharp: `B2Math.AABB_Union()` |
| **Contains** | `Contains(in aabb)` | `Contains(AABB a, AABB b)` static | Same logic |
| **Overlaps** | `CollisionUtils.TestOverlap(a, b)` | `AABB.Overlaps(a, b)` static | Same logic |

**Differences:**
- Box2D: `RayCast` uses `input.MaxFraction`; Box2DSharp has hardcoded `tmin > 1.0f` (RayCast uses different input structure).
- Box2DSharp adds `EnlargeAABB(ref a, ref b)` — not in Box2D.
- Box2DSharp has `(float, float, float, float)` constructor; Box2D does not.

**Verdict:** AABB core logic is **algorithmically identical**; API differs (methods vs static helpers).

---

## 3. DynamicTree (Broad Phase)

| Aspect | Box2D | Box2DSharp | Match |
|--------|-------|------------|-------|
| **Node structure** | TreeNode (AABB, Child1, Child2, Height, Parent/Next, UserData, Moved) | TreeNode (AABB, CategoryBits, Parent/Next, Child1, Child2, UserData, Height, Enlarged) | **Different** |
| **NullNode** | -1 | Core.NullIndex | Same |
| **AllocateNode** | Free list, double capacity | Free list, +50% capacity | Different growth |
| **CreateProxy** | `(AABB, object)` | `(AABB, categoryBits, userData)` | Different signatures |
| **MoveProxy** | `(proxyId, AABB, displacement)` — fat AABB + prediction | `(proxyId, AABB)` — no prediction | **Different** |
| **InsertLeaf** | Inline cost-based sibling selection | `FindBestSibling()` + SAH | **Different** |
| **Balance** | `Balance()` — rotate C up / B up | `RotateNodes()` — cost-based rotation | **Different** |
| **Query** | `Query(callback, AABB)` | `Query(AABB, maskBits, callback, context)` | Same concept |
| **RayCast** | `RayCast(inputCallback, input)` | `RayCast(ref input, maskBits, callback, context)` | Same algorithm (separating axis Gino p80) |
| **GetHeight** | `GetHeight()` | Same | Same |
| **GetAreaRatio** | `GetAreaRatio()` | Same | Same |
| **RebuildBottomUp** | O(n²) pair cost | Same | Same |
| **ShiftOrigin** | `ShiftOrigin(newOrigin)` | Same | Same |

**Key differences:**
- **Box2D** uses AABB fattening + displacement prediction; **Box2DSharp** uses `EnlargeProxy` and no prediction in `MoveProxy`.
- **Box2D** uses classic balance-by-height; **Box2DSharp** uses SAH (Surface Area Heuristic) and cost-based rotation.
- **Box2DSharp** has `CategoryBits`, `Enlarged`, `BuildTree`, `PartitionMid`, `Rebuild(bool fullBuild)` — Box2D does not.
- **Box2DSharp** has `ShapeCast` in tree; Box2D does not.

**Verdict:** Same tree concept (AABB tree, leaf insertion, removal), but **different implementations** — Box2DSharp is more advanced (SAH, cost-based rotation, rebuild).

---

## 4. TOI (Time of Impact)

| Aspect | Box2D | Box2DSharp | Match |
|--------|-------|------------|-------|
| **Entry point** | `TimeOfImpact.ComputeTimeOfImpact()` | `DistanceFunc.TimeOfImpact()` | Same algorithm |
| **Input** | ToiInput (ProxyA, ProxyB, SweepA, SweepB, Tmax) | TOIInput (same) | Same |
| **Output** | ToiOutput (State, Time) | TOIOutput (State, T) | Same |
| **States** | Unknown, Failed, Overlapped, Touching, Separated | Same + Hit | Same |
| **Target** | `target = Max(LinearSlop, totalRadius - 3*LinearSlop)` | `target = Max(LinearSlop, totalRadius - LinearSlop)` | Slightly different |
| **Outer loop** | Distance → SeparationFunction → root find | Same | **Identical** |
| **SeparationFunction** | Points, FaceA, FaceB | PointsType, FaceAType, FaceBType | **Identical** |
| **FindMinSeparation** | Same logic | Same logic | **Identical** |
| **Evaluate** | Same logic | Same logic | **Identical** |
| **Root find** | Secant + bisection, 50 iters | Same | **Identical** |

**Verdict:** TOI algorithm is **algorithmically identical** — only FP vs float and minor target constant.

---

## 5. Manifold Computation

| Aspect | Box2D | Box2DSharp | Match |
|--------|-------|------------|-------|
| **Manifold struct** | LocalNormal, LocalPoint, Type, Points[2], PointCount | Normal (world), Point1, Point2, PointCount | **Different** |
| **ManifoldType** | Circles, FaceA, FaceB | — | Different |
| **CollideCircles** | Yes | No | — |
| **CollidePolygonAndCircle** | Yes | No | — |
| **CollidePolygons** | Yes (SAT, clip) | No | — |
| **CollideEdgeAndCircle** | Yes | No | — |
| **CollideEdgeAndPolygon** | Yes | No | — |
| **ClipSegmentToLine** | Yes | No | — |
| **GetPointStates** | Yes | No | — |

**Verdict:** Box2D has full manifold pipeline (SAT, clip, contact points); Box2DSharp has **no manifold collision** — only distance/GJK and a simpler Manifold struct for contact resolution.

---

## 6. Shape Types and Geometric Properties

| Shape | Box2D | Box2DSharp | Match |
|-------|-------|------------|-------|
| **Circle** | CircleShape (class, Position, Radius) | Circle (struct, Center, Radius) | Same concept |
| **Polygon** | PolygonShape (class, Vertices[], Normals[], Centroid, Count) | Polygon (struct, FixedArray8, Centroid, Radius, Count) | Same concept |
| **Edge** | EdgeShape (Vertex0,1,2,3, OneSided) | Segment (Point1, Point2) | Different — Box2D has chain connectivity |
| **Chain** | ChainShape | ChainShape, ChainSegment | Similar |
| **Capsule** | — | Capsule (Center1, Center2, Radius) | Box2DSharp only |
| **DistanceProxy** | Set(Shape, index) | MakeProxy(vertices, count, radius) | Different — Box2D has shape-based; Box2DSharp has vertex-based |

**Box2D shapes:** OOP, `Shape` base, `GetChildCount`, `TestPoint`, `RayCast`, `ComputeAABB`, `ComputeMass`  
**Box2DSharp shapes:** Value types, `Geometry` static helpers (ComputePolygonCentroid, MakePolygon, ComputeCircleAABB, etc.)

---

## Summary Table

| Area | Algorithmically Identical | Same Signatures, Different Impl | Exists in One Only |
|------|---------------------------|----------------------------------|---------------------|
| **GJK Distance** | Yes | — | — |
| **Simplex Solve2/3** | Yes | — | — |
| **Shape Cast** | Yes | — | — |
| **AABB** | Yes | — | — |
| **TOI** | Yes | — | — |
| **DynamicTree** | — | Yes | Box2DSharp: SAH, rebuild, ShapeCast |
| **Manifold** | — | — | Box2D: full SAT, clip, Collide* |
| **Circle-Circle** | — | — | Box2D only |
| **Polygon-Polygon** | — | — | Box2D only |
| **Edge-Polygon** | — | — | Box2D only |
| **Edge-Circle** | — | — | Box2D only |
| **Polygon-Circle** | — | — | Box2D only |
| **Capsule** | — | — | Box2DSharp only |

---

## Recommendations for Unification

1. **GJK distance, simplex, shape cast, TOI:** Direct port — FP vs float is the only change.
2. **AABB:** Same logic; unify API (methods vs static helpers).
3. **DynamicTree:** Choose one strategy (Box2DSharp’s SAH/cost-based rotation is more advanced).
4. **Manifold:** Box2D has explicit `Collide*` functions; Box2DSharp relies on GJK. To support both SAT and GJK, port Box2D’s `Collide*` and `ClipSegmentToLine` into Box2DSharp.
5. **Shapes:** Box2D: OOP; Box2DSharp: value types. Decide on one shape model for the unified codebase.
