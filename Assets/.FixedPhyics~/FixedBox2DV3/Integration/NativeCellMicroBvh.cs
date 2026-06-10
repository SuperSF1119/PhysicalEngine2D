using System;
using Box2DSharp.Common;
using Unity.Collections;

namespace FixedBox2DV3.Integration.ECS
{
    /// <summary>
    /// Cell-local micro BVH used for dense Morton-grid cells.
    /// Includes touched-cell temporal cache policy (rebuild/refit-fast-path).
    /// </summary>
    public struct NativeCellMicroBvh : IDisposable
    {
        public struct MicroNode
        {
            public AABB Bounds;
            public int Left;
            public int Right;
            public int First;
            public short Count;
            public byte IsLeaf;
        }

        public struct CellBvhCacheMeta
        {
            public int LeafCount;
            public ulong MembershipHash;
            public uint LastTouchedStep;
            public ushort RefitCount;
        }

        struct LeafItem
        {
            public int ShapeSlot;
            public int ProxyKey;
            public AABB FatAabb;
            public uint Morton;
        }

        struct NodePair
        {
            public int A;
            public int B;
        }

        readonly Allocator _allocator;
        readonly int _evictUntouchedAfterFrames;

        NativeHashMap<ulong, CellBvhCacheMeta> _cellCache;
        NativeList<LeafItem> _leafItems;
        NativeList<MicroNode> _nodes;
        NativeList<int> _levelA;
        NativeList<int> _levelB;
        NativeList<NodePair> _pairStack;

        int _sparsePairwiseThreshold;
        int _leafSize;
        uint _frameIndex;

        public int SparsePairwiseThreshold => _sparsePairwiseThreshold;
        public int LeafSize => _leafSize;

        public NativeCellMicroBvh(
            int expectedDenseCellSize,
            Allocator allocator,
            int sparsePairwiseThreshold = 8,
            int leafSize = 4,
            int evictUntouchedAfterFrames = 120)
        {
            _allocator = allocator;
            _evictUntouchedAfterFrames = Math.Max(30, evictUntouchedAfterFrames);

            _cellCache = new NativeHashMap<ulong, CellBvhCacheMeta>(Math.Max(64, expectedDenseCellSize * 4), allocator);
            _leafItems = new NativeList<LeafItem>(Math.Max(32, expectedDenseCellSize), allocator);
            _nodes = new NativeList<MicroNode>(Math.Max(64, expectedDenseCellSize * 2), allocator);
            _levelA = new NativeList<int>(Math.Max(16, expectedDenseCellSize), allocator);
            _levelB = new NativeList<int>(Math.Max(16, expectedDenseCellSize), allocator);
            _pairStack = new NativeList<NodePair>(Math.Max(32, expectedDenseCellSize * 2), allocator);

            _sparsePairwiseThreshold = Math.Max(2, sparsePairwiseThreshold);
            _leafSize = Math.Max(2, Math.Min(8, leafSize));
            _frameIndex = 0;
        }

        public void SetTuning(int sparsePairwiseThreshold, int leafSize)
        {
            _sparsePairwiseThreshold = Math.Max(2, sparsePairwiseThreshold);
            _leafSize = Math.Max(2, Math.Min(8, leafSize));
        }

        public void BeginFrame(uint frameIndex)
        {
            _frameIndex = frameIndex;

            // Evict stale per-cell metadata to bound cache growth.
            if ((_frameIndex & 31) == 0 && _cellCache.IsCreated)
            {
                var keys = _cellCache.GetKeyArray(Allocator.Temp);
                for (int i = 0; i < keys.Length; i++)
                {
                    ulong key = keys[i];
                    if (!_cellCache.TryGetValue(key, out var meta))
                        continue;

                    if (_frameIndex - meta.LastTouchedStep > _evictUntouchedAfterFrames)
                        _cellCache.Remove(key);
                }
                keys.Dispose();
            }
        }

        public bool ShouldUseMicroBvh(int cellCount)
        {
            return cellCount > _sparsePairwiseThreshold;
        }

        public void BuildCellPairs(
            in NativeMortonGrid.MortonCellRange range,
            in NativeMortonGrid grid,
            ref NativeList<ShapePair> outPairs)
        {
            if (range.Count <= 1)
                return;

            _leafItems.Clear();
            _nodes.Clear();
            _levelA.Clear();
            _levelB.Clear();
            _pairStack.Clear();

            ulong membershipHash = 1469598103934665603UL; // FNV1a64 basis
            for (int i = 0; i < range.Count; i++)
            {
                var cellRef = grid.GetCellRefAt(range.Start + i);
                membershipHash ^= (uint)cellRef.ShapeSlot;
                membershipHash *= 1099511628211UL;

                _leafItems.Add(new LeafItem
                {
                    ShapeSlot = cellRef.ShapeSlot,
                    ProxyKey = cellRef.ProxyKey,
                    FatAabb = cellRef.FatAabb,
                    Morton = 0
                });
            }

            bool useRefitFastPath = false;
            if (_cellCache.TryGetValue(range.CellKey, out var cacheMeta))
            {
                bool membershipUnchanged = cacheMeta.MembershipHash == membershipHash &&
                                           cacheMeta.LeafCount == _leafItems.Length;
                useRefitFastPath = membershipUnchanged && cacheMeta.RefitCount < 16;
            }
            else
            {
                cacheMeta = default;
            }

            if (useRefitFastPath)
            {
                // Fast path: skip morton-sort and rebuild in current deterministic order.
                cacheMeta.RefitCount++;
            }
            else
            {
                ComputeLocalMortonCodes(in range, in grid);
                SortLeavesByMorton();
                cacheMeta.RefitCount = 0;
            }

            BuildTree();
            TraverseSelfPairs(ref outPairs);

            cacheMeta.LeafCount = _leafItems.Length;
            cacheMeta.MembershipHash = membershipHash;
            cacheMeta.LastTouchedStep = _frameIndex;
            if (_cellCache.ContainsKey(range.CellKey))
                _cellCache[range.CellKey] = cacheMeta;
            else
                _cellCache.TryAdd(range.CellKey, cacheMeta);
        }

        void ComputeLocalMortonCodes(in NativeMortonGrid.MortonCellRange range, in NativeMortonGrid grid)
        {
            FP cellSize = grid.CellSize;
            FP invCellSize = cellSize > FP.Zero ? FP.One / cellSize : FP.One;
            FP cellMinX = (FP)range.CellX * cellSize;
            FP cellMinY = (FP)range.CellY * cellSize;

            for (int i = 0; i < _leafItems.Length; i++)
            {
                var leaf = _leafItems[i];
                FVector2 c = AABB.Center(leaf.FatAabb);

                FP nx = (c.X - cellMinX) * invCellSize;
                FP ny = (c.Y - cellMinY) * invCellSize;

                if (nx < FP.Zero) nx = FP.Zero;
                if (ny < FP.Zero) ny = FP.Zero;
                if (nx > FP.One) nx = FP.One;
                if (ny > FP.One) ny = FP.One;

                uint qx = (uint)Math.Max(0, Math.Min(65535, (int)FP.Round(nx * (FP)65535)));
                uint qy = (uint)Math.Max(0, Math.Min(65535, (int)FP.Round(ny * (FP)65535)));

                leaf.Morton = MortonInterleave16((ushort)qx, (ushort)qy);
                _leafItems[i] = leaf;
            }
        }

        void SortLeavesByMorton()
        {
            // Deterministic insertion sort (dense cells are small/medium).
            for (int i = 1; i < _leafItems.Length; i++)
            {
                LeafItem key = _leafItems[i];
                int j = i - 1;
                while (j >= 0 && CompareLeaf(_leafItems[j], key) > 0)
                {
                    _leafItems[j + 1] = _leafItems[j];
                    j--;
                }
                _leafItems[j + 1] = key;
            }
        }

        void BuildTree()
        {
            for (int i = 0; i < _leafItems.Length; i += _leafSize)
            {
                int count = Math.Min(_leafSize, _leafItems.Length - i);
                AABB bounds = _leafItems[i].FatAabb;
                for (int k = 1; k < count; k++)
                {
                    var leaf = _leafItems[i + k];
                    bounds = AABB.Union(bounds, leaf.FatAabb);
                }

                int nodeIndex = _nodes.Length;
                _nodes.Add(new MicroNode
                {
                    Bounds = bounds,
                    Left = Core.NullIndex,
                    Right = Core.NullIndex,
                    First = i,
                    Count = (short)count,
                    IsLeaf = 1
                });
                _levelA.Add(nodeIndex);
            }

            while (_levelA.Length > 1)
            {
                _levelB.Clear();

                for (int i = 0; i < _levelA.Length; i += 2)
                {
                    if (i + 1 >= _levelA.Length)
                    {
                        _levelB.Add(_levelA[i]);
                        continue;
                    }

                    int left = _levelA[i];
                    int right = _levelA[i + 1];
                    var leftNode = _nodes[left];
                    var rightNode = _nodes[right];
                    AABB bounds = AABB.Union(leftNode.Bounds, rightNode.Bounds);

                    int parent = _nodes.Length;
                    _nodes.Add(new MicroNode
                    {
                        Bounds = bounds,
                        Left = left,
                        Right = right,
                        First = Core.NullIndex,
                        Count = 0,
                        IsLeaf = 0
                    });
                    _levelB.Add(parent);
                }

                var temp = _levelA;
                _levelA = _levelB;
                _levelB = temp;
            }
        }

        void TraverseSelfPairs(ref NativeList<ShapePair> outPairs)
        {
            if (_nodes.Length == 0)
                return;

            int root = _levelA[0];
            _pairStack.Add(new NodePair { A = root, B = root });

            while (_pairStack.Length > 0)
            {
                int last = _pairStack.Length - 1;
                NodePair pair = _pairStack[last];
                _pairStack.Length = last;

                var nodeA = _nodes[pair.A];
                var nodeB = _nodes[pair.B];

                if (!AABB.Overlaps(nodeA.Bounds, nodeB.Bounds))
                    continue;

                bool leafA = nodeA.IsLeaf != 0;
                bool leafB = nodeB.IsLeaf != 0;

                if (pair.A == pair.B)
                {
                    if (leafA)
                    {
                        EmitIntraLeafPairs(in nodeA, ref outPairs);
                    }
                    else
                    {
                        // Fixed push order for deterministic traversal.
                        _pairStack.Add(new NodePair { A = nodeA.Right, B = nodeA.Right });
                        _pairStack.Add(new NodePair { A = nodeA.Left, B = nodeA.Right });
                        _pairStack.Add(new NodePair { A = nodeA.Left, B = nodeA.Left });
                    }
                    continue;
                }

                if (leafA && leafB)
                {
                    EmitCrossLeafPairs(in nodeA, in nodeB, ref outPairs);
                }
                else if (leafA)
                {
                    _pairStack.Add(new NodePair { A = pair.A, B = nodeB.Right });
                    _pairStack.Add(new NodePair { A = pair.A, B = nodeB.Left });
                }
                else if (leafB)
                {
                    _pairStack.Add(new NodePair { A = nodeA.Right, B = pair.B });
                    _pairStack.Add(new NodePair { A = nodeA.Left, B = pair.B });
                }
                else
                {
                    // LL, LR, RL, RR
                    _pairStack.Add(new NodePair { A = nodeA.Right, B = nodeB.Right });
                    _pairStack.Add(new NodePair { A = nodeA.Right, B = nodeB.Left });
                    _pairStack.Add(new NodePair { A = nodeA.Left, B = nodeB.Right });
                    _pairStack.Add(new NodePair { A = nodeA.Left, B = nodeB.Left });
                }
            }
        }

        void EmitIntraLeafPairs(in MicroNode leaf, ref NativeList<ShapePair> outPairs)
        {
            for (int i = 0; i < leaf.Count; i++)
            {
                var a = _leafItems[leaf.First + i];
                for (int j = i + 1; j < leaf.Count; j++)
                {
                    var b = _leafItems[leaf.First + j];
                    if (a.ShapeSlot == b.ShapeSlot)
                        continue;
                    if (!AABB.Overlaps(a.FatAabb, b.FatAabb))
                        continue;
                    outPairs.Add(new ShapePair(a.ShapeSlot, b.ShapeSlot));
                }
            }
        }

        void EmitCrossLeafPairs(in MicroNode leafA, in MicroNode leafB, ref NativeList<ShapePair> outPairs)
        {
            for (int i = 0; i < leafA.Count; i++)
            {
                var a = _leafItems[leafA.First + i];
                for (int j = 0; j < leafB.Count; j++)
                {
                    var b = _leafItems[leafB.First + j];
                    if (a.ShapeSlot == b.ShapeSlot)
                        continue;
                    if (!AABB.Overlaps(a.FatAabb, b.FatAabb))
                        continue;
                    outPairs.Add(new ShapePair(a.ShapeSlot, b.ShapeSlot));
                }
            }
        }

        static int CompareLeaf(LeafItem a, LeafItem b)
        {
            if (a.Morton < b.Morton) return -1;
            if (a.Morton > b.Morton) return 1;
            if (a.ShapeSlot < b.ShapeSlot) return -1;
            if (a.ShapeSlot > b.ShapeSlot) return 1;
            return 0;
        }

        static uint MortonInterleave16(ushort x, ushort y)
        {
            return (uint)(Part1By1(x) | (Part1By1(y) << 1));
        }

        static uint Part1By1(ushort x)
        {
            uint v = x;
            v = (v | (v << 8)) & 0x00FF00FFU;
            v = (v | (v << 4)) & 0x0F0F0F0FU;
            v = (v | (v << 2)) & 0x33333333U;
            v = (v | (v << 1)) & 0x55555555U;
            return v;
        }

        public static void BuildCellPairsStatic(
            in NativeMortonGrid.MortonCellRange range,
            NativeArray<NativeMortonGrid.MortonCellRef> baseRefs,
            int leafSize,
            ref NativeList<ShapePair> outPairs)
        {
            if (range.Count <= 1) return;

            var leafItems = new NativeList<LeafItem>(range.Count, Allocator.Temp);
            var nodes = new NativeList<MicroNode>(range.Count * 2, Allocator.Temp);
            var levelA = new NativeList<int>(range.Count, Allocator.Temp);
            var levelB = new NativeList<int>(range.Count, Allocator.Temp);
            var pairStack = new NativeList<NodePair>(range.Count * 2, Allocator.Temp);

            for (int i = 0; i < range.Count; i++)
            {
                var cellRef = baseRefs[range.Start + i];
                leafItems.Add(new LeafItem
                {
                    ShapeSlot = cellRef.ShapeSlot,
                    ProxyKey = cellRef.ProxyKey,
                    FatAabb = cellRef.FatAabb,
                    Morton = 0
                });
            }

            ComputeLocalMortonCodesStatic(ref leafItems, in range, baseRefs);
            SortLeavesByMortonStatic(ref leafItems);
            BuildTreeStatic(ref leafItems, ref nodes, ref levelA, ref levelB, leafSize);
            TraverseSelfPairsStatic(ref nodes, ref levelA, ref pairStack, ref leafItems, ref outPairs);

            leafItems.Dispose();
            nodes.Dispose();
            levelA.Dispose();
            levelB.Dispose();
            pairStack.Dispose();
        }

        static void ComputeLocalMortonCodesStatic(
            ref NativeList<LeafItem> leafItems,
            in NativeMortonGrid.MortonCellRange range,
            NativeArray<NativeMortonGrid.MortonCellRef> baseRefs)
        {
            _ = baseRefs;
            FP cellMinX = (FP)range.CellX;
            FP cellMinY = (FP)range.CellY;
            FP scale = FP.FromRaw(65535L << 32);

            for (int i = 0; i < leafItems.Length; i++)
            {
                var leaf = leafItems[i];
                FVector2 c = AABB.Center(leaf.FatAabb);
                FP nx = c.X - cellMinX;
                FP ny = c.Y - cellMinY;
                if (nx < FP.Zero) nx = FP.Zero;
                if (ny < FP.Zero) ny = FP.Zero;
                if (nx > FP.One) nx = FP.One;
                if (ny > FP.One) ny = FP.One;
                long rxLong = (long)FP.Round(nx * scale);
                long ryLong = (long)FP.Round(ny * scale);
                uint qx = (uint)Math.Max(0L, Math.Min(65535L, rxLong));
                uint qy = (uint)Math.Max(0L, Math.Min(65535L, ryLong));
                leaf.Morton = MortonInterleave16((ushort)qx, (ushort)qy);
                leafItems[i] = leaf;
            }
        }

        static void SortLeavesByMortonStatic(ref NativeList<LeafItem> leafItems)
        {
            for (int i = 1; i < leafItems.Length; i++)
            {
                LeafItem key = leafItems[i];
                int j = i - 1;
                while (j >= 0 && CompareLeaf(leafItems[j], key) > 0)
                {
                    leafItems[j + 1] = leafItems[j];
                    j--;
                }
                leafItems[j + 1] = key;
            }
        }

        static void BuildTreeStatic(
            ref NativeList<LeafItem> leafItems,
            ref NativeList<MicroNode> nodes,
            ref NativeList<int> levelA,
            ref NativeList<int> levelB,
            int leafSize)
        {
            for (int i = 0; i < leafItems.Length; i += leafSize)
            {
                int count = Math.Min(leafSize, leafItems.Length - i);
                AABB bounds = leafItems[i].FatAabb;
                for (int k = 1; k < count; k++)
                    bounds = AABB.Union(bounds, leafItems[i + k].FatAabb);

                int nodeIndex = nodes.Length;
                nodes.Add(new MicroNode
                {
                    Bounds = bounds, Left = Core.NullIndex, Right = Core.NullIndex,
                    First = i, Count = (short)count, IsLeaf = 1
                });
                levelA.Add(nodeIndex);
            }

            while (levelA.Length > 1)
            {
                levelB.Clear();
                for (int i = 0; i < levelA.Length; i += 2)
                {
                    if (i + 1 >= levelA.Length) { levelB.Add(levelA[i]); continue; }
                    int left = levelA[i], right = levelA[i + 1];
                    AABB bounds = AABB.Union(nodes[left].Bounds, nodes[right].Bounds);
                    int parent = nodes.Length;
                    nodes.Add(new MicroNode
                    {
                        Bounds = bounds, Left = left, Right = right,
                        First = Core.NullIndex, Count = 0, IsLeaf = 0
                    });
                    levelB.Add(parent);
                }
                var temp = levelA; levelA = levelB; levelB = temp;
            }
        }

        static void TraverseSelfPairsStatic(
            ref NativeList<MicroNode> nodes,
            ref NativeList<int> levelA,
            ref NativeList<NodePair> pairStack,
            ref NativeList<LeafItem> leafItems,
            ref NativeList<ShapePair> outPairs)
        {
            if (nodes.Length == 0) return;
            int root = levelA[0];
            pairStack.Add(new NodePair { A = root, B = root });

            while (pairStack.Length > 0)
            {
                int last = pairStack.Length - 1;
                NodePair pair = pairStack[last];
                pairStack.Length = last;

                var nodeA = nodes[pair.A];
                var nodeB = nodes[pair.B];
                if (!AABB.Overlaps(nodeA.Bounds, nodeB.Bounds)) continue;

                bool leafA = nodeA.IsLeaf != 0;
                bool leafB = nodeB.IsLeaf != 0;

                if (pair.A == pair.B)
                {
                    if (leafA)
                    {
                        for (int i = 0; i < nodeA.Count; i++)
                        {
                            var a = leafItems[nodeA.First + i];
                            for (int j = i + 1; j < nodeA.Count; j++)
                            {
                                var b = leafItems[nodeA.First + j];
                                if (a.ShapeSlot == b.ShapeSlot) continue;
                                if (!AABB.Overlaps(a.FatAabb, b.FatAabb)) continue;
                                outPairs.Add(new ShapePair(a.ShapeSlot, b.ShapeSlot));
                            }
                        }
                    }
                    else
                    {
                        pairStack.Add(new NodePair { A = nodeA.Right, B = nodeA.Right });
                        pairStack.Add(new NodePair { A = nodeA.Left, B = nodeA.Right });
                        pairStack.Add(new NodePair { A = nodeA.Left, B = nodeA.Left });
                    }
                    continue;
                }

                if (leafA && leafB)
                {
                    for (int i = 0; i < nodeA.Count; i++)
                    {
                        var a = leafItems[nodeA.First + i];
                        for (int j = 0; j < nodeB.Count; j++)
                        {
                            var b = leafItems[nodeB.First + j];
                            if (a.ShapeSlot == b.ShapeSlot) continue;
                            if (!AABB.Overlaps(a.FatAabb, b.FatAabb)) continue;
                            outPairs.Add(new ShapePair(a.ShapeSlot, b.ShapeSlot));
                        }
                    }
                }
                else if (leafA)
                {
                    pairStack.Add(new NodePair { A = pair.A, B = nodeB.Right });
                    pairStack.Add(new NodePair { A = pair.A, B = nodeB.Left });
                }
                else if (leafB)
                {
                    pairStack.Add(new NodePair { A = nodeA.Right, B = pair.B });
                    pairStack.Add(new NodePair { A = nodeA.Left, B = pair.B });
                }
                else
                {
                    pairStack.Add(new NodePair { A = nodeA.Right, B = nodeB.Right });
                    pairStack.Add(new NodePair { A = nodeA.Right, B = nodeB.Left });
                    pairStack.Add(new NodePair { A = nodeA.Left, B = nodeB.Right });
                    pairStack.Add(new NodePair { A = nodeA.Left, B = nodeB.Left });
                }
            }
        }

        public void Dispose()
        {
            if (_cellCache.IsCreated) _cellCache.Dispose();
            if (_leafItems.IsCreated) _leafItems.Dispose();
            if (_nodes.IsCreated) _nodes.Dispose();
            if (_levelA.IsCreated) _levelA.Dispose();
            if (_levelB.IsCreated) _levelB.Dispose();
            if (_pairStack.IsCreated) _pairStack.Dispose();
        }
    }
}
