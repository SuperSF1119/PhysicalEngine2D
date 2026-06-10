using System;
using Box2DSharp.Common;
using Unity.Collections;

namespace FixedBox2DV3.Integration.ECS
{
    /// <summary>
    /// Temporal-coherent Morton grid for dynamic/kinematic broadphase candidates.
    /// Uses span cache + delta merge + touched-cell adjacency.
    /// </summary>
    public struct NativeMortonGrid : IDisposable
    {
        public struct MortonCellRef
        {
            public ulong CellKey;
            public int ShapeSlot;
            public int ProxyKey;
            public AABB FatAabb;
        }

        public struct MortonCellRange
        {
            public ulong CellKey;
            public int CellX;
            public int CellY;
            public int CellIndex;
            public int Start;
            public int Count;
        }

        public struct ProxyGridSpanCache
        {
            public int MinX;
            public int MaxX;
            public int MinY;
            public int MaxY;
            public byte IsValid;
            public byte IsLarge;
        }

        static readonly int[] NeighborDx = { -1, 0, 1, -1, 1, -1, 0, 1 };
        static readonly int[] NeighborDy = { -1, -1, -1, 0, 0, 1, 1, 1 };

        readonly Allocator _allocator;
        readonly int _maxAdjacencyTableCells;

        NativeList<MortonCellRef> _baseRefs;
        NativeList<MortonCellRef> _deltaAddRefs;
        NativeList<MortonCellRef> _deltaRemoveRefs;
        NativeList<MortonCellRef> _mergeScratchRefs;
        NativeList<MortonCellRange> _cellRanges;
        NativeList<ulong> _touchedCellKeys;
        NativeList<int> _touchedCellIndices;
        NativeList<int> _coordToCellIndex;
        NativeList<int> _cellAdjacency8;
        NativeList<int> _largeProxyFallback;
        NativeHashSet<int> _largeProxySet;
        NativeArray<ProxyGridSpanCache> _spanCache;
        int _largeProxyCount;

        FP _cellSize;
        long _cellSizeRaw;
        int _maxCellsPerShape;
        int _rebaseInterval;
        int _frameIndex;

        public FP CellSize => _cellSize;
        public int MaxCellsPerShape => _maxCellsPerShape;
        public int TouchedCellCount => _touchedCellIndices.IsCreated ? _touchedCellIndices.Length : 0;
        public int LargeProxyFallbackCount => _largeProxyFallback.IsCreated ? _largeProxyFallback.Length : 0;
        public int LargeProxyCount => _largeProxyCount;

        public NativeArray<MortonCellRef> BaseRefsAsArray() => _baseRefs.AsArray();
        public NativeArray<MortonCellRange> CellRangesAsArray() => _cellRanges.AsArray();
        public NativeArray<int> TouchedIndicesAsArray() => _touchedCellIndices.AsArray();
        public NativeArray<int> AdjacencyAsArray() => _cellAdjacency8.AsArray();
        public NativeArray<ProxyGridSpanCache> SpanCacheAsArray() => _spanCache;
        public NativeHashSet<int> LargeProxySetRef => _largeProxySet;

        public static bool ComputeSpanStatic(in AABB aabb, long cellSizeRaw, out ProxyGridSpanCache span, out int cellCount)
        {
            span = default;
            cellCount = 0;
            if (cellSizeRaw <= 0) return false;

            int minX = FloorDivRaw(aabb.LowerBound.X.RawValue, cellSizeRaw);
            int maxX = FloorDivRaw(aabb.UpperBound.X.RawValue, cellSizeRaw);
            int minY = FloorDivRaw(aabb.LowerBound.Y.RawValue, cellSizeRaw);
            int maxY = FloorDivRaw(aabb.UpperBound.Y.RawValue, cellSizeRaw);

            if (maxX < minX || maxY < minY) return false;

            long width = (long)maxX - minX + 1;
            long height = (long)maxY - minY + 1;
            if (width <= 0 || height <= 0) return false;

            long count = width * height;
            if (count > int.MaxValue) count = int.MaxValue;
            cellCount = (int)count;

            span.MinX = minX;
            span.MaxX = maxX;
            span.MinY = minY;
            span.MaxY = maxY;
            span.IsValid = 1;
            return true;
        }

        public static bool SpanEqualsStatic(in ProxyGridSpanCache a, in ProxyGridSpanCache b)
        {
            return a.MinX == b.MinX && a.MaxX == b.MaxX && a.MinY == b.MinY && a.MaxY == b.MaxY;
        }

        public long CellSizeRaw => _cellSizeRaw;

        public NativeMortonGrid(
            int expectedRefs,
            int shapeCapacity,
            Allocator allocator,
            FP cellSize,
            int maxCellsPerShape = 64,
            int rebaseInterval = 128,
            int maxAdjacencyTableCells = 262144)
        {
            _allocator = allocator;
            _maxAdjacencyTableCells = maxAdjacencyTableCells;

            _baseRefs = new NativeList<MortonCellRef>(Math.Max(64, expectedRefs), allocator);
            _deltaAddRefs = new NativeList<MortonCellRef>(Math.Max(64, expectedRefs / 4), allocator);
            _deltaRemoveRefs = new NativeList<MortonCellRef>(Math.Max(64, expectedRefs / 4), allocator);
            _mergeScratchRefs = new NativeList<MortonCellRef>(Math.Max(64, expectedRefs), allocator);
            _cellRanges = new NativeList<MortonCellRange>(Math.Max(32, expectedRefs / 8), allocator);
            _touchedCellKeys = new NativeList<ulong>(Math.Max(64, expectedRefs / 4), allocator);
            _touchedCellIndices = new NativeList<int>(Math.Max(32, expectedRefs / 8), allocator);
            _coordToCellIndex = new NativeList<int>(1, allocator);
            _cellAdjacency8 = new NativeList<int>(Math.Max(64, expectedRefs / 8 * 8), allocator);
            _largeProxyFallback = new NativeList<int>(Math.Max(16, expectedRefs / 16), allocator);
            _largeProxySet = new NativeHashSet<int>(Math.Max(64, expectedRefs / 4), allocator);
            _spanCache = new NativeArray<ProxyGridSpanCache>(Math.Max(16, shapeCapacity), allocator);

            _cellSize = cellSize > FP.Zero ? cellSize : FP.One;
            _cellSizeRaw = _cellSize.RawValue;
            _maxCellsPerShape = Math.Max(1, maxCellsPerShape);
            _rebaseInterval = Math.Max(16, rebaseInterval);
            _frameIndex = 0;
            _largeProxyCount = 0;
        }

        public void EnsureShapeCapacity(int shapeCapacity)
        {
            if (!_spanCache.IsCreated || shapeCapacity <= _spanCache.Length)
                return;

            int newCapacity = _spanCache.Length;
            while (newCapacity < shapeCapacity)
                newCapacity *= 2;

            var newCache = new NativeArray<ProxyGridSpanCache>(newCapacity, _allocator);
            NativeArray<ProxyGridSpanCache>.Copy(_spanCache, newCache, _spanCache.Length);
            _spanCache.Dispose();
            _spanCache = newCache;
        }

        public void SetTuning(FP cellSize, int maxCellsPerShape, int rebaseInterval)
        {
            _cellSize = cellSize > FP.Zero ? cellSize : FP.One;
            _cellSizeRaw = _cellSize.RawValue;
            _maxCellsPerShape = Math.Max(1, maxCellsPerShape);
            _rebaseInterval = Math.Max(16, rebaseInterval);
        }

        public void BeginFrame()
        {
            _deltaAddRefs.Clear();
            _deltaRemoveRefs.Clear();
            _mergeScratchRefs.Clear();
            _cellRanges.Clear();
            _touchedCellKeys.Clear();
            _touchedCellIndices.Clear();
            _coordToCellIndex.Clear();
            _cellAdjacency8.Clear();
            _largeProxyFallback.Clear();
        }

        public void RemoveProxy(int shapeSlot, int proxyKey)
        {
            if (shapeSlot < 0 || shapeSlot >= _spanCache.Length)
            {
                RemoveLargeProxy(proxyKey);
                return;
            }

            var oldSpan = _spanCache[shapeSlot];
            if (oldSpan.IsValid != 0)
            {
                if (oldSpan.IsLarge == 0)
                {
                    RemoveRefsForShape(ref _baseRefs, shapeSlot, proxyKey);
                    RemoveRefsForShape(ref _deltaAddRefs, shapeSlot, proxyKey);
                }

                oldSpan = default;
                _spanCache[shapeSlot] = oldSpan;
            }

            RemoveLargeProxy(proxyKey);
        }

        public bool UpdateProxy(int shapeSlot, int proxyKey, in AABB fatAabb)
        {
            if (shapeSlot < 0 || shapeSlot >= _spanCache.Length)
                return false;

            bool validNewSpan = TryComputeSpan(in fatAabb, out var newSpan, out int cellCount);
            if (!validNewSpan)
                return false;

            bool newIsLarge = cellCount > _maxCellsPerShape;
            newSpan.IsValid = 1;
            newSpan.IsLarge = (byte)(newIsLarge ? 1 : 0);

            var oldSpan = _spanCache[shapeSlot];
            bool oldValid = oldSpan.IsValid != 0;
            bool oldLarge = oldSpan.IsLarge != 0;

            if (oldValid && SpanEquals(in oldSpan, in newSpan) && oldLarge == newIsLarge)
            {
                if (newIsLarge)
                {
                    AddLargeProxy(proxyKey);
                    _largeProxyFallback.Add(proxyKey);
                }
                else
                {
                    // Span unchanged but proxy was buffered as moved; still process touched cells.
                    AppendTouchedKeys(in newSpan);
                }
                return false;
            }

            if (oldValid)
            {
                if (!oldLarge)
                    AppendSpanRefs(ref _deltaRemoveRefs, shapeSlot, proxyKey, default, in oldSpan);
                AppendTouchedKeys(in oldSpan);
            }

            if (newIsLarge)
            {
                AddLargeProxy(proxyKey);
                _largeProxyFallback.Add(proxyKey);
            }
            else
            {
                RemoveLargeProxy(proxyKey);
                AppendSpanRefs(ref _deltaAddRefs, shapeSlot, proxyKey, fatAabb, in newSpan);
                AppendTouchedKeys(in newSpan);
            }

            _spanCache[shapeSlot] = newSpan;
            return true;
        }

        public void FinalizeFrame()
        {
            _frameIndex++;

            if (_deltaAddRefs.Length > 0)
                SortCellRefs(ref _deltaAddRefs);
            if (_deltaRemoveRefs.Length > 0)
                SortCellRefs(ref _deltaRemoveRefs);

            MergeBaseWithDeltas();
            BuildCellRanges();

            if (_touchedCellKeys.Length > 0)
            {
                SortUlongs(ref _touchedCellKeys);
                DeduplicateSortedUlongs(ref _touchedCellKeys);
                BuildTouchedCellIndices();
                BuildAdjacency();
            }

            if (_frameIndex % _rebaseInterval == 0 && _deltaAddRefs.Length + _deltaRemoveRefs.Length > _baseRefs.Length / 4)
            {
                // Base refs are already merged in deterministic order. This marker keeps
                // periodic rebase behavior explicit without introducing a costly full rebuild.
            }
        }

        public bool IsLargeProxy(int proxyKey) => _largeProxySet.Contains(proxyKey);

        public int GetLargeProxyFallback(int index) => _largeProxyFallback[index];

        public MortonCellRange GetTouchedCellRange(int touchedIndex)
        {
            int rangeIndex = _touchedCellIndices[touchedIndex];
            return _cellRanges[rangeIndex];
        }

        public MortonCellRange GetCellRangeByIndex(int cellIndex) => _cellRanges[cellIndex];

        public MortonCellRef GetCellRefAt(int index) => _baseRefs[index];

        public int GetNeighborCellIndex(int touchedIndex, int neighborOffsetIndex)
        {
            int idx = touchedIndex * 8 + neighborOffsetIndex;
            if (idx < 0 || idx >= _cellAdjacency8.Length)
                return Core.NullIndex;
            return _cellAdjacency8[idx];
        }

        public static ulong MakeCellRefKey(ulong cellKey, int shapeSlot)
        {
            // Mixed hash key for sorting/searching in prefilters (not authoritative id).
            unchecked
            {
                return cellKey * 11400714819323198485UL ^ (uint)shapeSlot;
            }
        }

        static bool SpanEquals(in ProxyGridSpanCache a, in ProxyGridSpanCache b)
        {
            return a.MinX == b.MinX &&
                   a.MaxX == b.MaxX &&
                   a.MinY == b.MinY &&
                   a.MaxY == b.MaxY;
        }

        bool TryComputeSpan(in AABB aabb, out ProxyGridSpanCache span, out int cellCount)
        {
            span = default;
            cellCount = 0;

            if (_cellSizeRaw <= 0)
                return false;

            int minX = FloorDivRaw(aabb.LowerBound.X.RawValue, _cellSizeRaw);
            int maxX = FloorDivRaw(aabb.UpperBound.X.RawValue, _cellSizeRaw);
            int minY = FloorDivRaw(aabb.LowerBound.Y.RawValue, _cellSizeRaw);
            int maxY = FloorDivRaw(aabb.UpperBound.Y.RawValue, _cellSizeRaw);

            if (maxX < minX || maxY < minY)
                return false;

            long width = (long)maxX - minX + 1;
            long height = (long)maxY - minY + 1;
            if (width <= 0 || height <= 0)
                return false;

            long count = width * height;
            if (count > int.MaxValue)
                count = int.MaxValue;
            cellCount = (int)count;

            span.MinX = minX;
            span.MaxX = maxX;
            span.MinY = minY;
            span.MaxY = maxY;
            span.IsValid = 1;
            return true;
        }

        void AppendTouchedKeys(in ProxyGridSpanCache span)
        {
            for (int y = span.MinY; y <= span.MaxY; y++)
            {
                for (int x = span.MinX; x <= span.MaxX; x++)
                {
                    _touchedCellKeys.Add(EncodeCellKey(x, y));
                }
            }
        }

        void AppendSpanRefs(
            ref NativeList<MortonCellRef> dst,
            int shapeSlot,
            int proxyKey,
            in AABB fatAabb,
            in ProxyGridSpanCache span)
        {
            for (int y = span.MinY; y <= span.MaxY; y++)
            {
                for (int x = span.MinX; x <= span.MaxX; x++)
                {
                    dst.Add(new MortonCellRef
                    {
                        CellKey = EncodeCellKey(x, y),
                        ShapeSlot = shapeSlot,
                        ProxyKey = proxyKey,
                        FatAabb = fatAabb
                    });
                }
            }
        }

        static void RemoveRefsForShape(ref NativeList<MortonCellRef> refs, int shapeSlot, int proxyKey)
        {
            int write = 0;
            for (int i = 0; i < refs.Length; i++)
            {
                var r = refs[i];
                if (r.ShapeSlot == shapeSlot && r.ProxyKey == proxyKey)
                    continue;
                refs[write++] = r;
            }
            refs.Length = write;
        }

        void MergeBaseWithDeltas()
        {
            if (_deltaAddRefs.Length == 0 && _deltaRemoveRefs.Length == 0)
                return;

            _mergeScratchRefs.Clear();

            int bi = 0;
            int ai = 0;
            int ri = 0;
            bool hasLast = false;
            MortonCellRef last = default;

            while (bi < _baseRefs.Length || ai < _deltaAddRefs.Length)
            {
                bool takeAdd = ai < _deltaAddRefs.Length &&
                               (bi >= _baseRefs.Length || CompareCellRef(_deltaAddRefs[ai], _baseRefs[bi]) < 0);

                MortonCellRef cur;
                bool removed = false;

                if (takeAdd)
                {
                    cur = _deltaAddRefs[ai++];
                }
                else
                {
                    cur = _baseRefs[bi++];
                    while (ri < _deltaRemoveRefs.Length &&
                           CompareCellRef(_deltaRemoveRefs[ri], cur) < 0)
                    {
                        ri++;
                    }
                    removed = ri < _deltaRemoveRefs.Length &&
                              CompareCellRef(_deltaRemoveRefs[ri], cur) == 0;
                }

                if (removed)
                    continue;

                if (hasLast && CompareCellRef(last, cur) == 0)
                    continue;

                _mergeScratchRefs.Add(cur);
                last = cur;
                hasLast = true;
            }

            var temp = _baseRefs;
            _baseRefs = _mergeScratchRefs;
            _mergeScratchRefs = temp;
        }

        void BuildCellRanges()
        {
            _cellRanges.Clear();
            if (_baseRefs.Length == 0)
                return;

            int start = 0;
            ulong key = _baseRefs[0].CellKey;

            for (int i = 1; i <= _baseRefs.Length; i++)
            {
                bool endRange = i == _baseRefs.Length || _baseRefs[i].CellKey != key;
                if (!endRange)
                    continue;

                DecodeCellKey(key, out int cellX, out int cellY);
                _cellRanges.Add(new MortonCellRange
                {
                    CellKey = key,
                    CellX = cellX,
                    CellY = cellY,
                    CellIndex = _cellRanges.Length,
                    Start = start,
                    Count = i - start
                });

                if (i < _baseRefs.Length)
                {
                    start = i;
                    key = _baseRefs[i].CellKey;
                }
            }
        }

        void BuildTouchedCellIndices()
        {
            _touchedCellIndices.Clear();
            for (int i = 0; i < _touchedCellKeys.Length; i++)
            {
                int cellIndex = BinarySearchCellRange(_touchedCellKeys[i]);
                if (cellIndex != Core.NullIndex)
                    _touchedCellIndices.Add(cellIndex);
            }
        }

        void BuildAdjacency()
        {
            int touchedCount = _touchedCellIndices.Length;
            _cellAdjacency8.Clear();
            if (touchedCount == 0)
                return;

            int minX = int.MaxValue;
            int maxX = int.MinValue;
            int minY = int.MaxValue;
            int maxY = int.MinValue;

            for (int i = 0; i < touchedCount; i++)
            {
                var range = _cellRanges[_touchedCellIndices[i]];
                if (range.CellX < minX) minX = range.CellX;
                if (range.CellX > maxX) maxX = range.CellX;
                if (range.CellY < minY) minY = range.CellY;
                if (range.CellY > maxY) maxY = range.CellY;
            }

            minX -= 1;
            maxX += 1;
            minY -= 1;
            maxY += 1;

            long widthL = (long)maxX - minX + 1;
            long heightL = (long)maxY - minY + 1;
            bool canUseDenseTable = widthL > 0 &&
                                    heightL > 0 &&
                                    widthL * heightL <= _maxAdjacencyTableCells;

            int width = 0;
            if (canUseDenseTable)
            {
                width = (int)widthL;
                int total = (int)(widthL * heightL);
                _coordToCellIndex.ResizeUninitialized(total);
                for (int i = 0; i < total; i++)
                    _coordToCellIndex[i] = Core.NullIndex;

                for (int i = 0; i < _cellRanges.Length; i++)
                {
                    var range = _cellRanges[i];
                    if (range.CellX < minX || range.CellX > maxX || range.CellY < minY || range.CellY > maxY)
                        continue;

                    int idx = (range.CellY - minY) * width + (range.CellX - minX);
                    _coordToCellIndex[idx] = range.CellIndex;
                }
            }

            _cellAdjacency8.ResizeUninitialized(touchedCount * 8);
            for (int i = 0; i < _cellAdjacency8.Length; i++)
                _cellAdjacency8[i] = Core.NullIndex;

            for (int t = 0; t < touchedCount; t++)
            {
                var range = _cellRanges[_touchedCellIndices[t]];

                for (int n = 0; n < 8; n++)
                {
                    int nx = range.CellX + NeighborDx[n];
                    int ny = range.CellY + NeighborDy[n];

                    int neighborIndex;
                    if (canUseDenseTable)
                    {
                        if (nx < minX || nx > maxX || ny < minY || ny > maxY)
                        {
                            neighborIndex = Core.NullIndex;
                        }
                        else
                        {
                            int idx = (ny - minY) * width + (nx - minX);
                            neighborIndex = _coordToCellIndex[idx];
                        }
                    }
                    else
                    {
                        neighborIndex = BinarySearchCellRange(EncodeCellKey(nx, ny));
                    }

                    _cellAdjacency8[t * 8 + n] = neighborIndex;
                }
            }
        }

        int BinarySearchCellRange(ulong key)
        {
            int lo = 0;
            int hi = _cellRanges.Length - 1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                ulong mk = _cellRanges[mid].CellKey;
                if (mk == key)
                    return mid;
                if (mk < key) lo = mid + 1;
                else hi = mid - 1;
            }

            return Core.NullIndex;
        }

        static int CompareCellRef(MortonCellRef a, MortonCellRef b)
        {
            if (a.CellKey < b.CellKey) return -1;
            if (a.CellKey > b.CellKey) return 1;
            if (a.ShapeSlot < b.ShapeSlot) return -1;
            if (a.ShapeSlot > b.ShapeSlot) return 1;
            if (a.ProxyKey < b.ProxyKey) return -1;
            if (a.ProxyKey > b.ProxyKey) return 1;
            return 0;
        }

        static void SortCellRefs(ref NativeList<MortonCellRef> list)
        {
            if (list.Length < 2)
                return;
            QuickSortCellRefs(ref list, 0, list.Length - 1);
        }

        static void QuickSortCellRefs(ref NativeList<MortonCellRef> list, int left, int right)
        {
            int i = left;
            int j = right;
            MortonCellRef pivot = list[(left + right) >> 1];

            while (i <= j)
            {
                while (CompareCellRef(list[i], pivot) < 0) i++;
                while (CompareCellRef(list[j], pivot) > 0) j--;
                if (i <= j)
                {
                    var tmp = list[i];
                    list[i] = list[j];
                    list[j] = tmp;
                    i++;
                    j--;
                }
            }

            if (left < j) QuickSortCellRefs(ref list, left, j);
            if (i < right) QuickSortCellRefs(ref list, i, right);
        }

        static void SortUlongs(ref NativeList<ulong> list)
        {
            if (list.Length < 2)
                return;
            QuickSortUlongs(ref list, 0, list.Length - 1);
        }

        static void QuickSortUlongs(ref NativeList<ulong> list, int left, int right)
        {
            int i = left;
            int j = right;
            ulong pivot = list[(left + right) >> 1];

            while (i <= j)
            {
                while (list[i] < pivot) i++;
                while (list[j] > pivot) j--;
                if (i <= j)
                {
                    ulong tmp = list[i];
                    list[i] = list[j];
                    list[j] = tmp;
                    i++;
                    j--;
                }
            }

            if (left < j) QuickSortUlongs(ref list, left, j);
            if (i < right) QuickSortUlongs(ref list, i, right);
        }

        static void DeduplicateSortedUlongs(ref NativeList<ulong> list)
        {
            if (list.Length < 2)
                return;

            int write = 1;
            ulong last = list[0];
            for (int i = 1; i < list.Length; i++)
            {
                ulong v = list[i];
                if (v == last)
                    continue;
                list[write++] = v;
                last = v;
            }

            list.Length = write;
        }

        static int FloorDivRaw(long value, long divisor)
        {
            long q = value / divisor;
            long r = value % divisor;
            if (r != 0 && value < 0)
                q -= 1;
            return q <= int.MinValue ? int.MinValue : q >= int.MaxValue ? int.MaxValue : (int)q;
        }

        static ulong EncodeCellKey(int x, int y)
        {
            uint ux = (uint)(x ^ int.MinValue);
            uint uy = (uint)(y ^ int.MinValue);
            return MortonInterleave32(ux, uy);
        }

        static void DecodeCellKey(ulong key, out int x, out int y)
        {
            uint ux = MortonDeinterleave32(key);
            uint uy = MortonDeinterleave32(key >> 1);
            x = (int)(ux ^ 0x80000000u);
            y = (int)(uy ^ 0x80000000u);
        }

        static ulong MortonInterleave32(uint x, uint y)
        {
            return Part1By1(x) | (Part1By1(y) << 1);
        }

        static uint MortonDeinterleave32(ulong x)
        {
            x &= 0x5555555555555555UL;
            x = (x | (x >> 1)) & 0x3333333333333333UL;
            x = (x | (x >> 2)) & 0x0F0F0F0F0F0F0F0FUL;
            x = (x | (x >> 4)) & 0x00FF00FF00FF00FFUL;
            x = (x | (x >> 8)) & 0x0000FFFF0000FFFFUL;
            x = (x | (x >> 16)) & 0x00000000FFFFFFFFUL;
            return (uint)x;
        }

        static ulong Part1By1(uint x)
        {
            ulong v = x;
            v = (v | (v << 16)) & 0x0000FFFF0000FFFFUL;
            v = (v | (v << 8)) & 0x00FF00FF00FF00FFUL;
            v = (v | (v << 4)) & 0x0F0F0F0F0F0F0F0FUL;
            v = (v | (v << 2)) & 0x3333333333333333UL;
            v = (v | (v << 1)) & 0x5555555555555555UL;
            return v;
        }

        public void Dispose()
        {
            if (_baseRefs.IsCreated) _baseRefs.Dispose();
            if (_deltaAddRefs.IsCreated) _deltaAddRefs.Dispose();
            if (_deltaRemoveRefs.IsCreated) _deltaRemoveRefs.Dispose();
            if (_mergeScratchRefs.IsCreated) _mergeScratchRefs.Dispose();
            if (_cellRanges.IsCreated) _cellRanges.Dispose();
            if (_touchedCellKeys.IsCreated) _touchedCellKeys.Dispose();
            if (_touchedCellIndices.IsCreated) _touchedCellIndices.Dispose();
            if (_coordToCellIndex.IsCreated) _coordToCellIndex.Dispose();
            if (_cellAdjacency8.IsCreated) _cellAdjacency8.Dispose();
            if (_largeProxyFallback.IsCreated) _largeProxyFallback.Dispose();
            if (_largeProxySet.IsCreated) _largeProxySet.Dispose();
            if (_spanCache.IsCreated) _spanCache.Dispose();
        }

        public void ApplyPrecomputedUpdates(
            NativeArray<GridUpdateOutput> updates, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var u = updates[i];

                if (u.OldWasValid != 0 && u.OldWasLarge == 0 && u.SpanChanged != 0)
                    AppendSpanRefs(ref _deltaRemoveRefs, u.ShapeSlot, u.ProxyKey, default, in u.OldSpan);
                if (u.OldWasValid != 0)
                    AppendTouchedKeys(in u.OldSpan);

                if (u.NewIsLarge != 0)
                {
                    AddLargeProxy(u.ProxyKey);
                    _largeProxyFallback.Add(u.ProxyKey);
                }
                else
                {
                    RemoveLargeProxy(u.ProxyKey);
                    if (u.SpanChanged != 0)
                    {
                        AppendSpanRefs(ref _deltaAddRefs, u.ShapeSlot, u.ProxyKey, u.FatAabb, in u.NewSpan);
                        AppendTouchedKeys(in u.NewSpan);
                    }
                    else
                    {
                        AppendTouchedKeys(in u.NewSpan);
                    }
                }

                _spanCache[u.ShapeSlot] = u.NewSpan;
            }
        }

        void AddLargeProxy(int proxyKey)
        {
            if (_largeProxySet.Add(proxyKey))
                _largeProxyCount++;
        }

        void RemoveLargeProxy(int proxyKey)
        {
            if (_largeProxySet.Remove(proxyKey) && _largeProxyCount > 0)
                _largeProxyCount--;
        }
    }
}
