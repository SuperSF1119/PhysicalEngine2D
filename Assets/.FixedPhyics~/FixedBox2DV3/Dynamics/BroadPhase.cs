using System.Runtime.CompilerServices;
using Box2DSharp.Common;
using B2DTree = Box2DSharp.DynamicTree;

namespace FixedBox2DV3
{
    public class BroadPhase
    {
        public readonly B2DTree[] Trees = new B2DTree[Core.BodyTypeCount];

        public readonly B2HashSet MoveSet;
        public readonly B2Array<int> MoveArray;
        public readonly B2HashSet PairSet;

        int _pairsCapacity = 256;
        ulong[] _pairKeys = new ulong[256];
        int[] _pairA = new int[256];
        int[] _pairB = new int[256];
        int _pairCount;

        int _seenCapacity = 512;
        int _seenMask = 511;
        ulong[] _seenBuckets = new ulong[512];
        byte[] _seenOccupied = new byte[512];

        readonly QueryPairContext _queryCtx = new();
        static readonly Box2DSharp.TreeQueryCallbackFcn _queryPairCallback = QueryPairCallbackStatic;

        sealed class QueryPairContext
        {
            public BroadPhase BP;
            public int CapturedShapeA;
            public int ShapeArrayCount;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        bool SeenAdd(ulong key)
        {
            int idx = (int)(key * 0x9E3779B97F4A7C15UL >> 55) & _seenMask;
            int start = idx;
            while (true)
            {
                if (_seenOccupied[idx] == 0)
                {
                    _seenOccupied[idx] = 1;
                    _seenBuckets[idx] = key;
                    return true;
                }
                if (_seenBuckets[idx] == key)
                    return false;
                idx = (idx + 1) & _seenMask;
                if (idx == start)
                {
                    GrowSeen();
                    return SeenAdd(key);
                }
            }
        }

        void GrowSeen()
        {
            var oldBuckets = _seenBuckets;
            var oldOccupied = _seenOccupied;
            _seenCapacity *= 2;
            _seenMask = _seenCapacity - 1;
            _seenBuckets = B2ArrayPool<ulong>.Shared.Rent(_seenCapacity);
            _seenOccupied = B2ArrayPool<byte>.Shared.Rent(_seenCapacity);
            System.Array.Clear(_seenBuckets, 0, _seenBuckets.Length);
            System.Array.Clear(_seenOccupied, 0, _seenOccupied.Length);
            B2ArrayPool<ulong>.Shared.Return(oldBuckets);
            B2ArrayPool<byte>.Shared.Return(oldOccupied);
        }

        void SeenClear()
        {
            System.Array.Clear(_seenOccupied, 0, _seenCapacity);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void AddPair(int sA, int sB)
        {
            if (_pairCount >= _pairsCapacity)
            {
                int newCap = _pairsCapacity * 2;
                ResizePooled(ref _pairKeys, _pairsCapacity, newCap);
                ResizePooled(ref _pairA, _pairsCapacity, newCap);
                ResizePooled(ref _pairB, _pairsCapacity, newCap);
                _pairsCapacity = newCap;
            }
            int a = sA < sB ? sA : sB;
            int b = sA < sB ? sB : sA;
            _pairKeys[_pairCount] = Core.ShapePairKey(a, b);
            _pairA[_pairCount] = a;
            _pairB[_pairCount] = b;
            _pairCount++;
        }

        static void ResizePooled<T>(ref T[] arr, int usedCount, int newCapacity)
        {
            var newArr = B2ArrayPool<T>.Shared.Rent(newCapacity);
            System.Array.Copy(arr, newArr, usedCount);
            B2ArrayPool<T>.Shared.Return(arr);
            arr = newArr;
        }

        int _existCapacity = 512;
        int _existMask = 511;
        ulong[] _existBuckets = new ulong[512];
        byte[] _existOccupied = new byte[512];

        void ExistClear()
        {
            System.Array.Clear(_existOccupied, 0, _existCapacity);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void ExistAdd(ulong key)
        {
            int idx = (int)(key * 0x9E3779B97F4A7C15UL >> 55) & _existMask;
            while (true)
            {
                if (_existOccupied[idx] == 0)
                {
                    _existOccupied[idx] = 1;
                    _existBuckets[idx] = key;
                    return;
                }
                if (_existBuckets[idx] == key) return;
                idx = (idx + 1) & _existMask;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        bool ExistContains(ulong key)
        {
            int idx = (int)(key * 0x9E3779B97F4A7C15UL >> 55) & _existMask;
            while (true)
            {
                if (_existOccupied[idx] == 0) return false;
                if (_existBuckets[idx] == key) return true;
                idx = (idx + 1) & _existMask;
            }
        }

        void EnsureExistCapacity(int count)
        {
            int needed = count * 2;
            if (needed <= _existCapacity) return;
            var oldBuckets = _existBuckets;
            var oldOccupied = _existOccupied;
            while (_existCapacity < needed) _existCapacity *= 2;
            _existMask = _existCapacity - 1;
            _existBuckets = B2ArrayPool<ulong>.Shared.Rent(_existCapacity);
            _existOccupied = B2ArrayPool<byte>.Shared.Rent(_existCapacity);
            System.Array.Clear(_existBuckets, 0, _existBuckets.Length);
            System.Array.Clear(_existOccupied, 0, _existOccupied.Length);
            B2ArrayPool<ulong>.Shared.Return(oldBuckets);
            B2ArrayPool<byte>.Shared.Return(oldOccupied);
        }

        void EnsureSeenCapacity(int count)
        {
            int needed = count * 2;
            if (needed <= _seenCapacity) return;
            var oldBuckets = _seenBuckets;
            var oldOccupied = _seenOccupied;
            while (_seenCapacity < needed) _seenCapacity *= 2;
            _seenMask = _seenCapacity - 1;
            _seenBuckets = B2ArrayPool<ulong>.Shared.Rent(_seenCapacity);
            _seenOccupied = B2ArrayPool<byte>.Shared.Rent(_seenCapacity);
            System.Array.Clear(_seenBuckets, 0, _seenBuckets.Length);
            System.Array.Clear(_seenOccupied, 0, _seenOccupied.Length);
            B2ArrayPool<ulong>.Shared.Return(oldBuckets);
            B2ArrayPool<byte>.Shared.Return(oldOccupied);
        }

        static bool QueryPairCallbackStatic(int hitProxyId, int hitShapeIndex, object ctx)
        {
            var q = (QueryPairContext)ctx;
            if (hitShapeIndex == q.CapturedShapeA) return true;
            if (hitShapeIndex < 0 || hitShapeIndex >= q.ShapeArrayCount) return true;

            ulong pairKey = Core.ShapePairKey(q.CapturedShapeA, hitShapeIndex);
            if (!q.BP.SeenAdd(pairKey))
                return true;

            q.BP.AddPair(q.CapturedShapeA, hitShapeIndex);
            return true;
        }

        public BroadPhase()
        {
            MoveSet = new B2HashSet(16);
            MoveArray = new B2Array<int>(16);
            PairSet = new B2HashSet(32);

            for (var i = 0; i < Core.BodyTypeCount; ++i)
                Trees[i] = new B2DTree();
        }

        public void PreAllocate(int bodyCount)
        {
            int pairCap = System.Math.Max(_pairsCapacity, bodyCount * 2);
            if (pairCap > _pairsCapacity)
            {
                ResizePooled(ref _pairKeys, 0, pairCap);
                ResizePooled(ref _pairA, 0, pairCap);
                ResizePooled(ref _pairB, 0, pairCap);
                _pairsCapacity = pairCap;
            }

            int hashCap = 1;
            int needed = bodyCount * 8;
            while (hashCap < needed) hashCap *= 2;

            if (hashCap > _seenCapacity)
            {
                var oldBuckets = _seenBuckets;
                var oldOccupied = _seenOccupied;
                _seenCapacity = hashCap;
                _seenMask = hashCap - 1;
                _seenBuckets = B2ArrayPool<ulong>.Shared.Rent(hashCap);
                _seenOccupied = B2ArrayPool<byte>.Shared.Rent(hashCap);
                System.Array.Clear(_seenBuckets, 0, _seenBuckets.Length);
                System.Array.Clear(_seenOccupied, 0, _seenOccupied.Length);
                B2ArrayPool<ulong>.Shared.Return(oldBuckets);
                B2ArrayPool<byte>.Shared.Return(oldOccupied);
            }

            int existNeeded = bodyCount * 4;
            int existCap = 1;
            while (existCap < existNeeded) existCap *= 2;
            if (existCap > _existCapacity)
            {
                var oldBuckets = _existBuckets;
                var oldOccupied = _existOccupied;
                _existCapacity = existCap;
                _existMask = existCap - 1;
                _existBuckets = B2ArrayPool<ulong>.Shared.Rent(existCap);
                _existOccupied = B2ArrayPool<byte>.Shared.Rent(existCap);
                System.Array.Clear(_existBuckets, 0, _existBuckets.Length);
                System.Array.Clear(_existOccupied, 0, _existOccupied.Length);
                B2ArrayPool<ulong>.Shared.Return(oldBuckets);
                B2ArrayPool<byte>.Shared.Return(oldOccupied);
            }
        }

        public void DestroyBroadPhase()
        {
            for (var i = 0; i < Core.BodyTypeCount; ++i)
                Trees[i].Destroy();
            MoveSet.DestroySet();
            MoveArray.Dispose();
            PairSet.ClearSet();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int ProxyType(int key) => key & 3;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int ProxyId(int key) => key >> 2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int ProxyKey(int id, BodyType type) => (id << 2) | (int)type;

        public void BufferMove(int proxyKey)
        {
            if (!MoveSet.AddKey(proxyKey + 1))
                MoveArray.Push(proxyKey);
        }

        public void UnBufferMove(int proxyKey)
        {
            if (MoveSet.RemoveKey(proxyKey + 1))
            {
                for (int i = 0; i < MoveArray.Count; ++i)
                {
                    if (MoveArray[i] == proxyKey)
                    {
                        MoveArray.RemoveSwap(i);
                        break;
                    }
                }
            }
        }

        public int CreateProxy(BodyType proxyType, AABB aabb, ulong categoryBits, int shapeIndex, bool forcePairCreation)
        {
            System.Diagnostics.Debug.Assert((int)proxyType >= 0 && (int)proxyType < Core.BodyTypeCount);
            int proxyId = Trees[(int)proxyType].CreateProxy(aabb, categoryBits, shapeIndex);
            int proxyKey = ProxyKey(proxyId, proxyType);
            if (proxyType != BodyType.StaticBody || forcePairCreation)
                BufferMove(proxyKey);
            return proxyKey;
        }

        public void DestroyProxy(int proxyKey)
        {
            UnBufferMove(proxyKey);
            var proxyType = ProxyType(proxyKey);
            int proxyId = ProxyId(proxyKey);
            Trees[proxyType].DestroyProxy(proxyId);
        }

        public void MoveProxy(int proxyKey, AABB aabb)
        {
            var proxyType = ProxyType(proxyKey);
            var proxyId = ProxyId(proxyKey);
            Trees[proxyType].MoveProxy(proxyId, aabb);
            BufferMove(proxyKey);
        }

        public void RebuildTrees()
        {
            Trees[(int)BodyType.DynamicBody].Rebuild(false);
            Trees[(int)BodyType.KinematicBody].Rebuild(false);
        }

        public static void UpdateBroadPhasePairs(World world)
        {
            var bp = world.BroadPhase;
            int moveCount = bp.MoveArray.Count;
            if (moveCount == 0)
                return;

            bp.PreAllocate(world.BodyArray.Count);

            bp.EnsureSeenCapacity(moveCount * 4);
            bp.SeenClear();
            bp._pairCount = 0;

            var qctx = bp._queryCtx;
            qctx.BP = bp;
            qctx.ShapeArrayCount = world.ShapeArray.Count;

            for (int m = 0; m < moveCount; m++)
            {
                int proxyKey = bp.MoveArray[m];
                int proxyType = ProxyType(proxyKey);
                int proxyId = ProxyId(proxyKey);

                var tree = bp.Trees[proxyType];
                int shapeIndexA = tree.GetUserData(proxyId);
                if (shapeIndexA < 0 || shapeIndexA >= world.ShapeArray.Count)
                    continue;

                var shapeA = world.ShapeArray[shapeIndexA];
                if (shapeA.Id == Core.NullIndex) continue;

                AABB queryAABB = shapeA.FatAABB;
                ulong maskBits = shapeA.Filter.MaskBits;
                qctx.CapturedShapeA = shapeIndexA;

                for (int t = 0; t < Core.BodyTypeCount; t++)
                {
                    if ((BodyType)t == BodyType.BodyTypeCount) continue;

                    bool staticVsStatic = proxyType == (int)BodyType.StaticBody && t == (int)BodyType.StaticBody;
                    if (staticVsStatic) continue;

                    bp.Trees[t].Query(queryAABB, maskBits, _queryPairCallback, qctx);
                }
            }

            bp.MoveArray.Clear();
            bp.MoveSet.ClearSet();

            var awakeSet = world.SolverSetArray[SolverSetType.AwakeSet];
            int existingCount = awakeSet.Contacts.Count;
            bp.EnsureExistCapacity(existingCount);
            bp.ExistClear();
            for (int i = 0; i < existingCount; i++)
            {
                var c = awakeSet.Contacts.Data[i];
                if (c != null && c.ContactId != Core.NullIndex)
                    bp.ExistAdd(Core.ShapePairKey(c.ShapeIdA, c.ShapeIdB));
            }

            int pairCount = bp._pairCount;
            for (int i = 0; i < pairCount; i++)
            {
                int sA = bp._pairA[i];
                int sB = bp._pairB[i];

                if (bp.ExistContains(bp._pairKeys[i]))
                    continue;

                var shapeA = world.ShapeArray[sA];
                var shapeB = world.ShapeArray[sB];
                if (shapeA.Id == Core.NullIndex || shapeB.Id == Core.NullIndex) continue;

                int bodyIdA = shapeA.BodyId;
                int bodyIdB = shapeB.BodyId;
                if (bodyIdA == bodyIdB) continue;

                ref var bodyA = ref world.BodyArray[bodyIdA];
                ref var bodyB = ref world.BodyArray[bodyIdB];

                if (bodyA.Type == BodyType.StaticBody && bodyB.Type == BodyType.StaticBody)
                    continue;

                bool filterOk = (shapeA.Filter.CategoryBits & shapeB.Filter.MaskBits) != 0 &&
                                (shapeB.Filter.CategoryBits & shapeA.Filter.MaskBits) != 0;
                if (!filterOk) continue;

                if (bodyA.IsSleeping) Body.WakeBodyById(world, bodyIdA);
                if (bodyB.IsSleeping) Body.WakeBodyById(world, bodyIdB);

                Contact.CreateContact(world, shapeA, bodyIdA, shapeB, bodyIdB);
                bp.ExistAdd(bp._pairKeys[i]);
            }
        }
    }
}
