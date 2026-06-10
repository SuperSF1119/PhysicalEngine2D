using System;
using Box2DSharp.Common;
using Unity.Collections;
using FixedBox2DV3;

namespace FixedBox2DV3.Integration.ECS
{
    public struct ShapePair : IEquatable<ShapePair>, IComparable<ShapePair>
    {
        public int ShapeSlotA;
        public int ShapeSlotB;

        public ShapePair(int a, int b)
        {
            if (a < b) { ShapeSlotA = a; ShapeSlotB = b; }
            else { ShapeSlotA = b; ShapeSlotB = a; }
        }

        public long Key => ((long)ShapeSlotA << 32) | (uint)ShapeSlotB;
        public bool Equals(ShapePair other) => ShapeSlotA == other.ShapeSlotA && ShapeSlotB == other.ShapeSlotB;
        public override int GetHashCode() => ShapeSlotA * 397 ^ ShapeSlotB;
        public int CompareTo(ShapePair other)
        {
            long ka = Key, kb = other.Key;
            return ka < kb ? -1 : ka > kb ? 1 : 0;
        }
    }

    public struct MoveCommand
    {
        public int ProxyKey;
        public AABB FatAABB;
    }

    public struct GridUpdateOutput
    {
        public int ShapeSlot;
        public int ProxyKey;
        public AABB FatAabb;
        public NativeMortonGrid.ProxyGridSpanCache NewSpan;
        public NativeMortonGrid.ProxyGridSpanCache OldSpan;
        public byte OldWasValid;
        public byte OldWasLarge;
        public byte NewIsLarge;
        public byte SpanChanged;
    }

    public struct MovedProxyData
    {
        public int ProxyKey;
        public AABB FatAabb;
        public int ShapeSlot;
        public BodyType MovedType;
    }

    /// <summary>
    /// Broadphase with static BVH + temporal-coherent Morton grid (dynamic/kinematic)
    /// + dense-cell MicroBVH + legacy tree-query fallback path.
    /// ProxyKey encoding: (proxyId &lt;&lt; 2) | bodyType
    /// </summary>
    public struct NativeBroadPhase : IDisposable
    {
        struct SmallBloom128
        {
            ulong _low;
            ulong _high;

            static bool GetBit(ulong mask, int bit) => (mask & (1UL << bit)) != 0;
            static void SetBit(ref ulong mask, int bit) => mask |= 1UL << bit;

            public bool MaybeSeenAndSet(long key)
            {
                ulong h = ((ulong)key * 11400714819323198485UL) ^ ((ulong)key >> 7);
                int b0 = (int)(h & 127);
                int b1 = (int)((h >> 32) & 127);

                bool s0;
                bool s1;

                if (b0 < 64)
                {
                    s0 = GetBit(_low, b0);
                    SetBit(ref _low, b0);
                }
                else
                {
                    int bit = b0 - 64;
                    s0 = GetBit(_high, bit);
                    SetBit(ref _high, bit);
                }

                if (b1 < 64)
                {
                    s1 = GetBit(_low, b1);
                    SetBit(ref _low, b1);
                }
                else
                {
                    int bit = b1 - 64;
                    s1 = GetBit(_high, bit);
                    SetBit(ref _high, bit);
                }

                return s0 && s1;
            }
        }

        static readonly int[] ForwardNeighborOffsets = { 4, 6, 7, 5 };

        public NativeDynamicTree StaticTree;
        public NativeDynamicTree KinematicTree;
        public NativeDynamicTree DynamicTree;
        public NativeMortonGrid TemporalGrid;
        public NativeCellMicroBvh CellMicroBvh;
        public NativeHashSet<long> ExistingPairSet;
        public NativeList<int> MoveArray;
        public NativeHashSet<int> MoveSet;
        uint _frameCounter;

        public NativeBroadPhase(int capacity, Allocator allocator)
        {
            StaticTree = new NativeDynamicTree(capacity, allocator);
            KinematicTree = new NativeDynamicTree(capacity / 4, allocator);
            DynamicTree = new NativeDynamicTree(capacity, allocator);
            TemporalGrid = new NativeMortonGrid(
                expectedRefs: Math.Max(128, capacity * 4),
                shapeCapacity: Math.Max(16, capacity),
                allocator: allocator,
                cellSize: FP.One,
                maxCellsPerShape: 64,
                rebaseInterval: 128);
            CellMicroBvh = new NativeCellMicroBvh(
                expectedDenseCellSize: 32,
                allocator: allocator,
                sparsePairwiseThreshold: 8,
                leafSize: 4,
                evictUntouchedAfterFrames: 120);
            ExistingPairSet = new NativeHashSet<long>(capacity, allocator);
            MoveArray = new NativeList<int>(capacity / 2, allocator);
            MoveSet = new NativeHashSet<int>(capacity / 2, allocator);
            _frameCounter = 0;
        }

        public static int EncodeProxyKey(int proxyId, BodyType type) => (proxyId << 2) | (int)type;
        public static int DecodeProxyId(int proxyKey) => proxyKey >> 2;
        public static BodyType DecodeBodyType(int proxyKey) => (BodyType)(proxyKey & 3);

        public void EnsureShapeCapacity(int shapeCapacity)
        {
            TemporalGrid.EnsureShapeCapacity(shapeCapacity);
        }

        public void SetGridTuning(FP cellSize, int maxCellsPerShape, int sparseThreshold, int leafSize, int rebaseInterval)
        {
            TemporalGrid.SetTuning(cellSize, maxCellsPerShape, rebaseInterval);
            CellMicroBvh.SetTuning(sparseThreshold, leafSize);
        }

        public int CreateProxy(BodyType type, AABB aabb, ulong categoryBits, int shapeSlot)
        {
            int proxyId;
            switch (type)
            {
                case BodyType.StaticBody:
                    proxyId = StaticTree.CreateProxy(aabb, categoryBits, shapeSlot);
                    break;
                case BodyType.KinematicBody:
                    proxyId = KinematicTree.CreateProxy(aabb, categoryBits, shapeSlot);
                    break;
                default:
                    proxyId = DynamicTree.CreateProxy(aabb, categoryBits, shapeSlot);
                    break;
            }

            int proxyKey = EncodeProxyKey(proxyId, type);
            if (type != BodyType.StaticBody)
                BufferMove(proxyKey);

            return proxyKey;
        }

        public void DestroyProxy(int proxyKey)
        {
            BodyType type = DecodeBodyType(proxyKey);
            int proxyId = DecodeProxyId(proxyKey);
            int shapeSlot;

            switch (type)
            {
                case BodyType.StaticBody:
                    shapeSlot = StaticTree.GetUserData(proxyId);
                    StaticTree.DestroyProxy(proxyId);
                    break;
                case BodyType.KinematicBody:
                    shapeSlot = KinematicTree.GetUserData(proxyId);
                    KinematicTree.DestroyProxy(proxyId);
                    TemporalGrid.RemoveProxy(shapeSlot, proxyKey);
                    break;
                default:
                    shapeSlot = DynamicTree.GetUserData(proxyId);
                    DynamicTree.DestroyProxy(proxyId);
                    TemporalGrid.RemoveProxy(shapeSlot, proxyKey);
                    break;
            }
            UnBufferMove(proxyKey);
        }

        public void MoveProxy(int proxyKey, AABB aabb)
        {
            BodyType type = DecodeBodyType(proxyKey);
            int proxyId = DecodeProxyId(proxyKey);

            bool moved;
            switch (type)
            {
                case BodyType.StaticBody:
                    moved = StaticTree.MoveProxy(proxyId, aabb);
                    break;
                case BodyType.KinematicBody:
                    moved = KinematicTree.MoveProxy(proxyId, aabb);
                    break;
                default:
                    moved = DynamicTree.MoveProxy(proxyId, aabb);
                    break;
            }
            if (moved)
                BufferMove(proxyKey);
        }

        public ulong GetProxyCategoryBits(int proxyKey)
        {
            BodyType type = DecodeBodyType(proxyKey);
            int proxyId = DecodeProxyId(proxyKey);
            switch (type)
            {
                case BodyType.StaticBody:
                    return StaticTree.GetCategoryBits(proxyId);
                case BodyType.KinematicBody:
                    return KinematicTree.GetCategoryBits(proxyId);
                default:
                    return DynamicTree.GetCategoryBits(proxyId);
            }
        }

        public void BufferMove(int proxyKey)
        {
            if (MoveSet.Add(proxyKey))
                MoveArray.Add(proxyKey);
        }

        public void UnBufferMove(int proxyKey)
        {
            MoveSet.Remove(proxyKey);
        }

        /// <summary>
        /// Find all new overlapping shape pairs from moved proxies.
        /// Returns pairs not already in ExistingPairSet.
        /// Static-vs-Static pairs are excluded.
        /// </summary>
        public void FindNewPairs(ref NativeList<ShapePair> newPairs)
        {
            if (MoveArray.Length == 0)
                return;

            _frameCounter++;
            TemporalGrid.BeginFrame();
            CellMicroBvh.BeginFrame(_frameCounter);

            // Update temporal grid only from moved dynamic/kinematic proxies.
            for (int m = 0; m < MoveArray.Length; m++)
            {
                int proxyKey = MoveArray[m];
                if (!MoveSet.Contains(proxyKey))
                    continue;

                BodyType movedType = DecodeBodyType(proxyKey);
                if (movedType == BodyType.StaticBody)
                    continue;

                if (!TryGetProxyState(proxyKey, out _, out _, out int movedShapeSlot, out AABB fatAabb))
                    continue;

                TemporalGrid.UpdateProxy(movedShapeSlot, proxyKey, fatAabb);
            }

            TemporalGrid.FinalizeFrame();

            var seenPairs = new NativeHashSet<long>(Math.Max(64, MoveArray.Length * 8), Allocator.Temp);
            var queryProxyIds = new NativeList<int>(64, Allocator.Temp);
            var cellCandidates = new NativeList<ShapePair>(128, Allocator.Temp);
            var bloom = new SmallBloom128();

            // Cell-local candidate generation for touched cells.
            for (int t = 0; t < TemporalGrid.TouchedCellCount; t++)
            {
                var rangeA = TemporalGrid.GetTouchedCellRange(t);

                cellCandidates.Clear();
                if (CellMicroBvh.ShouldUseMicroBvh(rangeA.Count))
                {
                    CellMicroBvh.BuildCellPairs(in rangeA, in TemporalGrid, ref cellCandidates);
                }
                else
                {
                    BuildInCellCandidates(in rangeA, ref cellCandidates);
                }
                EmitCandidates(ref cellCandidates, ref bloom, ref seenPairs, ref newPairs);

                for (int i = 0; i < ForwardNeighborOffsets.Length; i++)
                {
                    int neighborIndex = TemporalGrid.GetNeighborCellIndex(t, ForwardNeighborOffsets[i]);
                    if (neighborIndex == Core.NullIndex)
                        continue;

                    var rangeB = TemporalGrid.GetCellRangeByIndex(neighborIndex);
                    cellCandidates.Clear();
                    BuildCrossCellCandidates(in rangeA, in rangeB, ref cellCandidates);
                    EmitCandidates(ref cellCandidates, ref bloom, ref seenPairs, ref newPairs);
                }
            }

            bool hasLargeProxies = TemporalGrid.LargeProxyCount > 0;

            // Fallback tree queries for static-tree interactions and large-proxy interactions.
            for (int m = 0; m < MoveArray.Length; m++)
            {
                int proxyKey = MoveArray[m];
                if (!MoveSet.Contains(proxyKey))
                    continue;

                if (!TryGetProxyState(proxyKey, out BodyType movedType, out _, out int movedShapeSlot, out AABB fatAabb))
                    continue;

                bool movedIsLarge = TemporalGrid.IsLargeProxy(proxyKey);

                // Dynamic/Kinematic vs Static always comes from static BVH.
                if (movedType != BodyType.StaticBody)
                {
                    QueryProxyTreeForPairs(
                        ref StaticTree,
                        BodyType.StaticBody,
                        in fatAabb,
                        movedShapeSlot,
                        movedType,
                        allowOnlyLargeOthers: false,
                        ref queryProxyIds,
                        ref bloom,
                        ref seenPairs,
                        ref newPairs);
                }

                // If any large proxies exist, small moved proxies still need large-proxy interactions
                // from tree fallback because large proxies are not inserted into grid cells.
                if (movedType == BodyType.StaticBody || movedIsLarge || hasLargeProxies)
                {
                    QueryProxyTreeForPairs(
                        ref KinematicTree,
                        BodyType.KinematicBody,
                        in fatAabb,
                        movedShapeSlot,
                        movedType,
                        allowOnlyLargeOthers: movedType != BodyType.StaticBody && !movedIsLarge,
                        ref queryProxyIds,
                        ref bloom,
                        ref seenPairs,
                        ref newPairs);

                    QueryProxyTreeForPairs(
                        ref DynamicTree,
                        BodyType.DynamicBody,
                        in fatAabb,
                        movedShapeSlot,
                        movedType,
                        allowOnlyLargeOthers: movedType != BodyType.StaticBody && !movedIsLarge,
                        ref queryProxyIds,
                        ref bloom,
                        ref seenPairs,
                        ref newPairs);
                }
            }

            seenPairs.Dispose();
            queryProxyIds.Dispose();
            cellCandidates.Dispose();

            MoveArray.Clear();
            MoveSet.Clear();
        }

        public void FindNewPairsLegacy(ref NativeList<ShapePair> newPairs)
        {
            var queryResults = new NativeList<int>(64, Allocator.Temp);
            var seenPairs = new NativeHashSet<long>(Math.Max(64, MoveArray.Length * 4), Allocator.Temp);
            var bloom = new SmallBloom128();

            for (int m = 0; m < MoveArray.Length; m++)
            {
                int proxyKey = MoveArray[m];
                if (!MoveSet.Contains(proxyKey))
                    continue;

                BodyType movedType = DecodeBodyType(proxyKey);
                int proxyId = DecodeProxyId(proxyKey);

                AABB fatAabb;
                int movedShapeSlot;
                switch (movedType)
                {
                    case BodyType.StaticBody:
                        fatAabb = StaticTree.GetAABB(proxyId);
                        movedShapeSlot = StaticTree.GetUserData(proxyId);
                        break;
                    case BodyType.KinematicBody:
                        fatAabb = KinematicTree.GetAABB(proxyId);
                        movedShapeSlot = KinematicTree.GetUserData(proxyId);
                        break;
                    default:
                        fatAabb = DynamicTree.GetAABB(proxyId);
                        movedShapeSlot = DynamicTree.GetUserData(proxyId);
                        break;
                }
                ulong maskBits = ulong.MaxValue;

                QueryTreeForPairsLegacy(ref StaticTree, fatAabb, maskBits, movedShapeSlot, movedType, BodyType.StaticBody,
                    ref queryResults, ref bloom, ref seenPairs, ref newPairs);

                QueryTreeForPairsLegacy(ref KinematicTree, fatAabb, maskBits, movedShapeSlot, movedType, BodyType.KinematicBody,
                    ref queryResults, ref bloom, ref seenPairs, ref newPairs);

                QueryTreeForPairsLegacy(ref DynamicTree, fatAabb, maskBits, movedShapeSlot, movedType, BodyType.DynamicBody,
                    ref queryResults, ref bloom, ref seenPairs, ref newPairs);
            }

            seenPairs.Dispose();
            queryResults.Dispose();

            MoveArray.Clear();
            MoveSet.Clear();
        }

        bool TryGetProxyState(int proxyKey, out BodyType movedType, out int proxyId, out int movedShapeSlot, out AABB fatAabb)
        {
            movedType = DecodeBodyType(proxyKey);
            proxyId = DecodeProxyId(proxyKey);
            movedShapeSlot = Core.NullIndex;
            fatAabb = default;

            switch (movedType)
            {
                case BodyType.StaticBody:
                    fatAabb = StaticTree.GetAABB(proxyId);
                    movedShapeSlot = StaticTree.GetUserData(proxyId);
                    return true;
                case BodyType.KinematicBody:
                    fatAabb = KinematicTree.GetAABB(proxyId);
                    movedShapeSlot = KinematicTree.GetUserData(proxyId);
                    return true;
                default:
                    fatAabb = DynamicTree.GetAABB(proxyId);
                    movedShapeSlot = DynamicTree.GetUserData(proxyId);
                    return true;
            }
        }

        void BuildInCellCandidates(
            in NativeMortonGrid.MortonCellRange range,
            ref NativeList<ShapePair> outPairs)
        {
            for (int i = 0; i < range.Count; i++)
            {
                var a = TemporalGrid.GetCellRefAt(range.Start + i);
                for (int j = i + 1; j < range.Count; j++)
                {
                    var b = TemporalGrid.GetCellRefAt(range.Start + j);
                    if (a.ShapeSlot == b.ShapeSlot)
                        continue;
                    if (!AABB.Overlaps(a.FatAabb, b.FatAabb))
                        continue;
                    outPairs.Add(new ShapePair(a.ShapeSlot, b.ShapeSlot));
                }
            }
        }

        void BuildCrossCellCandidates(
            in NativeMortonGrid.MortonCellRange rangeA,
            in NativeMortonGrid.MortonCellRange rangeB,
            ref NativeList<ShapePair> outPairs)
        {
            for (int i = 0; i < rangeA.Count; i++)
            {
                var a = TemporalGrid.GetCellRefAt(rangeA.Start + i);
                for (int j = 0; j < rangeB.Count; j++)
                {
                    var b = TemporalGrid.GetCellRefAt(rangeB.Start + j);
                    if (a.ShapeSlot == b.ShapeSlot)
                        continue;
                    if (!AABB.Overlaps(a.FatAabb, b.FatAabb))
                        continue;
                    outPairs.Add(new ShapePair(a.ShapeSlot, b.ShapeSlot));
                }
            }
        }

        void EmitCandidates(
            ref NativeList<ShapePair> candidates,
            ref SmallBloom128 bloom,
            ref NativeHashSet<long> seenPairs,
            ref NativeList<ShapePair> newPairs)
        {
            for (int i = 0; i < candidates.Length; i++)
            {
                var pair = candidates[i];
                long key = pair.Key;
                bool maybeSeen = bloom.MaybeSeenAndSet(key);

                if (maybeSeen && seenPairs.Contains(key))
                    continue;

                if (!seenPairs.Add(key))
                    continue;

                if (ExistingPairSet.Contains(key))
                    continue;

                newPairs.Add(pair);
            }
        }

        void QueryProxyTreeForPairs(
            ref NativeDynamicTree tree,
            BodyType treeType,
            in AABB queryAabb,
            int movedShapeSlot,
            BodyType movedType,
            bool allowOnlyLargeOthers,
            ref NativeList<int> queryProxyIds,
            ref SmallBloom128 bloom,
            ref NativeHashSet<long> seenPairs,
            ref NativeList<ShapePair> newPairs)
        {
            if (movedType == BodyType.StaticBody && treeType == BodyType.StaticBody)
                return;

            queryProxyIds.Clear();
            tree.QueryProxyIds(queryAabb, ulong.MaxValue, ref queryProxyIds);

            for (int i = 0; i < queryProxyIds.Length; i++)
            {
                int otherProxyId = queryProxyIds[i];
                int otherShapeSlot = tree.GetUserData(otherProxyId);
                if (otherShapeSlot == movedShapeSlot)
                    continue;

                if (allowOnlyLargeOthers)
                {
                    int otherProxyKey = EncodeProxyKey(otherProxyId, treeType);
                    if (!TemporalGrid.IsLargeProxy(otherProxyKey))
                        continue;
                }

                // Large-vs-large and large-vs-small are both handled here.
                var pair = new ShapePair(movedShapeSlot, otherShapeSlot);
                long key = pair.Key;
                bool maybeSeen = bloom.MaybeSeenAndSet(key);
                if (maybeSeen && seenPairs.Contains(key))
                    continue;
                if (!seenPairs.Add(key))
                    continue;
                if (ExistingPairSet.Contains(key))
                    continue;
                newPairs.Add(pair);
            }
        }

        void QueryTreeForPairsLegacy(
            ref NativeDynamicTree tree, AABB queryAabb, ulong maskBits,
            int movedShapeSlot, BodyType movedType, BodyType treeType,
            ref NativeList<int> queryResults, ref SmallBloom128 bloom, ref NativeHashSet<long> seenPairs,
            ref NativeList<ShapePair> newPairs)
        {
            if (movedType == BodyType.StaticBody && treeType == BodyType.StaticBody)
                return;

            queryResults.Clear();
            tree.Query(queryAabb, maskBits, ref queryResults);

            for (int i = 0; i < queryResults.Length; i++)
            {
                int otherShapeSlot = queryResults[i];
                if (otherShapeSlot == movedShapeSlot)
                    continue;

                var pair = new ShapePair(movedShapeSlot, otherShapeSlot);
                long key = pair.Key;

                bool maybeSeen = bloom.MaybeSeenAndSet(key);
                if (maybeSeen && seenPairs.Contains(key))
                    continue;

                if (!seenPairs.Add(key))
                    continue;

                if (ExistingPairSet.Contains(key))
                    continue;

                newPairs.Add(pair);
            }
        }

        public void PrepareMovedProxyArray(ref NativeList<MovedProxyData> output)
        {
            output.Clear();
            for (int m = 0; m < MoveArray.Length; m++)
            {
                int proxyKey = MoveArray[m];
                if (!MoveSet.Contains(proxyKey)) continue;

                if (!TryGetProxyState(proxyKey, out BodyType movedType, out _, out int shapeSlot, out AABB fatAabb))
                    continue;

                output.Add(new MovedProxyData
                {
                    ProxyKey = proxyKey,
                    FatAabb = fatAabb,
                    ShapeSlot = shapeSlot,
                    MovedType = movedType
                });
            }
        }

        public void ClearMoveBuffers()
        {
            MoveArray.Clear();
            MoveSet.Clear();
        }

        /// <summary>Register a contact pair as existing (prevents re-creation).</summary>
        public void AddExistingPair(int shapeSlotA, int shapeSlotB)
        {
            var pair = new ShapePair(shapeSlotA, shapeSlotB);
            ExistingPairSet.Add(pair.Key);
        }

        /// <summary>Remove a contact pair from the existing set (contact destroyed).</summary>
        public void RemoveExistingPair(int shapeSlotA, int shapeSlotB)
        {
            var pair = new ShapePair(shapeSlotA, shapeSlotB);
            ExistingPairSet.Remove(pair.Key);
        }

        public void Dispose()
        {
            StaticTree.Dispose();
            KinematicTree.Dispose();
            DynamicTree.Dispose();
            TemporalGrid.Dispose();
            CellMicroBvh.Dispose();
            if (ExistingPairSet.IsCreated) ExistingPairSet.Dispose();
            if (MoveArray.IsCreated) MoveArray.Dispose();
            if (MoveSet.IsCreated) MoveSet.Dispose();
        }
    }
}
