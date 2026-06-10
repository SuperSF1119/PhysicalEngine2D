using System;
using System.Runtime.InteropServices;
using Box2DSharp.Common;
using Unity.Collections;

namespace FixedBox2DV3.Integration.ECS
{
    /// <summary>
    /// Burst-compatible AABB dynamic tree. Replaces Box2DSharp.DynamicTree.
    /// TreeNode is 64 bytes (1 cache line). Stack-based query returns results
    /// in a NativeList instead of using delegates.
    /// </summary>
    public struct NativeDynamicTree : IDisposable
    {
        const int NULL_NODE = -1;
        const int STACK_CAPACITY = 256;

        static AABB MergeAABB(in AABB a, in AABB b)
        {
            return new AABB(
                new FVector2(FP.Min(a.LowerBound.X, b.LowerBound.X), FP.Min(a.LowerBound.Y, b.LowerBound.Y)),
                new FVector2(FP.Max(a.UpperBound.X, b.UpperBound.X), FP.Max(a.UpperBound.Y, b.UpperBound.Y)));
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct TreeNode
        {
            public AABB Aabb;
            public ulong CategoryBits;
            public int UserData;
            public int Parent;
            public int Child1;
            public int Child2;
            public int Height;
            public int NextFree;

            public bool IsLeaf => Child1 == NULL_NODE;
        }

        NativeList<TreeNode> _nodes;
        int _root;
        int _freeList;
        int _nodeCount;

        public int Root => _root;
        public int NodeCount => _nodeCount;

        public NativeDynamicTree(int initialCapacity, Allocator allocator)
        {
            _nodes = new NativeList<TreeNode>(initialCapacity, allocator);
            _root = NULL_NODE;
            _freeList = NULL_NODE;
            _nodeCount = 0;
        }

        public int CreateProxy(AABB aabb, ulong categoryBits, int userData)
        {
            int proxyId = AllocNode();
            ref var node = ref _nodes.ElementAt(proxyId);
            node.Aabb = aabb;
            node.CategoryBits = categoryBits;
            node.UserData = userData;
            node.Height = 0;
            node.Child1 = NULL_NODE;
            node.Child2 = NULL_NODE;

            InsertLeaf(proxyId);
            return proxyId;
        }

        public void DestroyProxy(int proxyId)
        {
            RemoveLeaf(proxyId);
            FreeNode(proxyId);
        }

        public bool MoveProxy(int proxyId, AABB newAabb)
        {
            ref var node = ref _nodes.ElementAt(proxyId);
            if (AABB.Contains(in node.Aabb, in newAabb))
                return false;

            RemoveLeaf(proxyId);
            node.Aabb = newAabb;
            InsertLeaf(proxyId);
            return true;
        }

        public AABB GetAABB(int proxyId) => _nodes[proxyId].Aabb;
        public int GetUserData(int proxyId) => _nodes[proxyId].UserData;
        public ulong GetCategoryBits(int proxyId) => _nodes[proxyId].CategoryBits;

        /// <summary>
        /// AABB overlap query. Returns all leaf userDatas whose AABBs overlap the query.
        /// Burst-compatible: no delegates, writes to output list.
        /// </summary>
        public void Query(AABB queryAabb, ulong maskBits, ref NativeList<int> results)
        {
            if (_root == NULL_NODE)
                return;

            var stack = new NativeList<int>(STACK_CAPACITY, Allocator.Temp);
            stack.Add(_root);

            while (stack.Length > 0)
            {
                int nodeId = stack[stack.Length - 1];
                stack.Length -= 1;

                if (nodeId == NULL_NODE)
                    continue;

                var node = _nodes[nodeId];

                if (!AABB.Overlaps(queryAabb, node.Aabb))
                    continue;

                if (node.IsLeaf)
                {
                    if ((node.CategoryBits & maskBits) != 0)
                        results.Add(node.UserData);
                }
                else
                {
                    stack.Add(node.Child1);
                    stack.Add(node.Child2);
                }
            }
            stack.Dispose();
        }

        /// <summary>
        /// Query returning proxy IDs (not user data). Useful when you need
        /// to call GetAABB/GetUserData on results.
        /// </summary>
        public void QueryProxyIds(AABB queryAabb, ulong maskBits, ref NativeList<int> proxyIds)
        {
            if (_root == NULL_NODE)
                return;

            var stack = new NativeList<int>(STACK_CAPACITY, Allocator.Temp);
            stack.Add(_root);

            while (stack.Length > 0)
            {
                int nodeId = stack[stack.Length - 1];
                stack.Length -= 1;

                if (nodeId == NULL_NODE)
                    continue;

                var node = _nodes[nodeId];
                if (!AABB.Overlaps(queryAabb, node.Aabb))
                    continue;

                if (node.IsLeaf)
                {
                    if ((node.CategoryBits & maskBits) != 0)
                        proxyIds.Add(nodeId);
                }
                else
                {
                    stack.Add(node.Child1);
                    stack.Add(node.Child2);
                }
            }
            stack.Dispose();
        }

        int AllocNode()
        {
            if (_freeList != NULL_NODE)
            {
                int id = _freeList;
                _freeList = _nodes[id].NextFree;
                _nodes.ElementAt(id) = default;
                _nodes.ElementAt(id).Parent = NULL_NODE;
                _nodes.ElementAt(id).Child1 = NULL_NODE;
                _nodes.ElementAt(id).Child2 = NULL_NODE;
                _nodes.ElementAt(id).NextFree = NULL_NODE;
                _nodeCount++;
                return id;
            }

            var newNode = new TreeNode
            {
                Parent = NULL_NODE,
                Child1 = NULL_NODE,
                Child2 = NULL_NODE,
                NextFree = NULL_NODE,
                Height = -1
            };
            _nodes.Add(newNode);
            _nodeCount++;
            return _nodes.Length - 1;
        }

        void FreeNode(int nodeId)
        {
            _nodes.ElementAt(nodeId) = default;
            _nodes.ElementAt(nodeId).NextFree = _freeList;
            _nodes.ElementAt(nodeId).Height = -1;
            _nodes.ElementAt(nodeId).Parent = NULL_NODE;
            _nodes.ElementAt(nodeId).Child1 = NULL_NODE;
            _nodes.ElementAt(nodeId).Child2 = NULL_NODE;
            _freeList = nodeId;
            _nodeCount--;
        }

        void InsertLeaf(int leaf)
        {
            if (_root == NULL_NODE)
            {
                _root = leaf;
                _nodes.ElementAt(leaf).Parent = NULL_NODE;
                return;
            }

            AABB leafAabb = _nodes[leaf].Aabb;
            int index = _root;

            while (!_nodes[index].IsLeaf)
            {
                int child1 = _nodes[index].Child1;
                int child2 = _nodes[index].Child2;

                FP area = _nodes[index].Aabb.Perimeter;
                AABB combinedAabb = MergeAABB(_nodes[index].Aabb, leafAabb);
                FP combinedArea = combinedAabb.Perimeter;

                FP cost = (FP)2 * combinedArea;
                FP inheritanceCost = (FP)2 * (combinedArea - area);

                FP cost1;
                if (_nodes[child1].IsLeaf)
                {
                    cost1 = MergeAABB(leafAabb, _nodes[child1].Aabb).Perimeter + inheritanceCost;
                }
                else
                {
                    FP oldArea = _nodes[child1].Aabb.Perimeter;
                    FP newArea = MergeAABB(leafAabb, _nodes[child1].Aabb).Perimeter;
                    cost1 = (newArea - oldArea) + inheritanceCost;
                }

                FP cost2;
                if (_nodes[child2].IsLeaf)
                {
                    cost2 = MergeAABB(leafAabb, _nodes[child2].Aabb).Perimeter + inheritanceCost;
                }
                else
                {
                    FP oldArea = _nodes[child2].Aabb.Perimeter;
                    FP newArea = MergeAABB(leafAabb, _nodes[child2].Aabb).Perimeter;
                    cost2 = (newArea - oldArea) + inheritanceCost;
                }

                if (cost < cost1 && cost < cost2)
                    break;

                index = cost1 < cost2 ? child1 : child2;
            }

            int sibling = index;
            int oldParent = _nodes[sibling].Parent;
            int newParent = AllocNode();

            ref var np = ref _nodes.ElementAt(newParent);
            np.Parent = oldParent;
            np.UserData = -1;
            np.Aabb = MergeAABB(leafAabb, _nodes[sibling].Aabb);
            np.Height = _nodes[sibling].Height + 1;

            if (oldParent != NULL_NODE)
            {
                ref var op = ref _nodes.ElementAt(oldParent);
                if (op.Child1 == sibling)
                    op.Child1 = newParent;
                else
                    op.Child2 = newParent;
                np.Child1 = sibling;
                np.Child2 = leaf;
                _nodes.ElementAt(sibling).Parent = newParent;
                _nodes.ElementAt(leaf).Parent = newParent;
            }
            else
            {
                np.Child1 = sibling;
                np.Child2 = leaf;
                _nodes.ElementAt(sibling).Parent = newParent;
                _nodes.ElementAt(leaf).Parent = newParent;
                _root = newParent;
            }

            FixHeightsAndAabbs(newParent);
        }

        void RemoveLeaf(int leaf)
        {
            if (leaf == _root)
            {
                _root = NULL_NODE;
                return;
            }

            int parent = _nodes[leaf].Parent;
            int grandParent = _nodes[parent].Parent;
            int sibling = _nodes[parent].Child1 == leaf
                ? _nodes[parent].Child2
                : _nodes[parent].Child1;

            if (grandParent != NULL_NODE)
            {
                ref var gp = ref _nodes.ElementAt(grandParent);
                if (gp.Child1 == parent)
                    gp.Child1 = sibling;
                else
                    gp.Child2 = sibling;
                _nodes.ElementAt(sibling).Parent = grandParent;
                FreeNode(parent);
                FixHeightsAndAabbs(grandParent);
            }
            else
            {
                _root = sibling;
                _nodes.ElementAt(sibling).Parent = NULL_NODE;
                FreeNode(parent);
            }
        }

        void FixHeightsAndAabbs(int index)
        {
            while (index != NULL_NODE)
            {
                index = Balance(index);
                int child1 = _nodes[index].Child1;
                int child2 = _nodes[index].Child2;

                if (child1 == NULL_NODE || child2 == NULL_NODE)
                    break;

                ref var node = ref _nodes.ElementAt(index);
                node.Height = 1 + Math.Max(_nodes[child1].Height, _nodes[child2].Height);
                node.Aabb = MergeAABB(_nodes[child1].Aabb, _nodes[child2].Aabb);
                index = node.Parent;
            }
        }

        int Balance(int iA)
        {
            if (_nodes[iA].IsLeaf || _nodes[iA].Height < 2)
                return iA;

            int iB = _nodes[iA].Child1;
            int iC = _nodes[iA].Child2;
            int balance = _nodes[iC].Height - _nodes[iB].Height;

            if (balance > 1)
                return RotateRight(iA, iB, iC);
            if (balance < -1)
                return RotateLeft(iA, iB, iC);
            return iA;
        }

        int RotateRight(int iA, int iB, int iC)
        {
            int iF = _nodes[iC].Child1;
            int iG = _nodes[iC].Child2;

            _nodes.ElementAt(iC).Child1 = iA;
            _nodes.ElementAt(iC).Parent = _nodes[iA].Parent;
            _nodes.ElementAt(iA).Parent = iC;

            if (_nodes[iC].Parent != NULL_NODE)
            {
                ref var p = ref _nodes.ElementAt(_nodes[iC].Parent);
                if (p.Child1 == iA) p.Child1 = iC;
                else p.Child2 = iC;
            }
            else
            {
                _root = iC;
            }

            if (_nodes[iF].Height > _nodes[iG].Height)
            {
                _nodes.ElementAt(iC).Child2 = iF;
                _nodes.ElementAt(iA).Child2 = iG;
                _nodes.ElementAt(iG).Parent = iA;
                _nodes.ElementAt(iA).Aabb = MergeAABB(_nodes[iB].Aabb, _nodes[iG].Aabb);
                _nodes.ElementAt(iC).Aabb = MergeAABB(_nodes[iA].Aabb, _nodes[iF].Aabb);
                _nodes.ElementAt(iA).Height = 1 + Math.Max(_nodes[iB].Height, _nodes[iG].Height);
                _nodes.ElementAt(iC).Height = 1 + Math.Max(_nodes[iA].Height, _nodes[iF].Height);
            }
            else
            {
                _nodes.ElementAt(iC).Child2 = iG;
                _nodes.ElementAt(iA).Child2 = iF;
                _nodes.ElementAt(iF).Parent = iA;
                _nodes.ElementAt(iA).Aabb = MergeAABB(_nodes[iB].Aabb, _nodes[iF].Aabb);
                _nodes.ElementAt(iC).Aabb = MergeAABB(_nodes[iA].Aabb, _nodes[iG].Aabb);
                _nodes.ElementAt(iA).Height = 1 + Math.Max(_nodes[iB].Height, _nodes[iF].Height);
                _nodes.ElementAt(iC).Height = 1 + Math.Max(_nodes[iA].Height, _nodes[iG].Height);
            }
            return iC;
        }

        int RotateLeft(int iA, int iB, int iC)
        {
            int iD = _nodes[iB].Child1;
            int iE = _nodes[iB].Child2;

            _nodes.ElementAt(iB).Child1 = iA;
            _nodes.ElementAt(iB).Parent = _nodes[iA].Parent;
            _nodes.ElementAt(iA).Parent = iB;

            if (_nodes[iB].Parent != NULL_NODE)
            {
                ref var p = ref _nodes.ElementAt(_nodes[iB].Parent);
                if (p.Child1 == iA) p.Child1 = iB;
                else p.Child2 = iB;
            }
            else
            {
                _root = iB;
            }

            if (_nodes[iD].Height > _nodes[iE].Height)
            {
                _nodes.ElementAt(iB).Child2 = iD;
                _nodes.ElementAt(iA).Child1 = iE;
                _nodes.ElementAt(iE).Parent = iA;
                _nodes.ElementAt(iA).Aabb = MergeAABB(_nodes[iC].Aabb, _nodes[iE].Aabb);
                _nodes.ElementAt(iB).Aabb = MergeAABB(_nodes[iA].Aabb, _nodes[iD].Aabb);
                _nodes.ElementAt(iA).Height = 1 + Math.Max(_nodes[iC].Height, _nodes[iE].Height);
                _nodes.ElementAt(iB).Height = 1 + Math.Max(_nodes[iA].Height, _nodes[iD].Height);
            }
            else
            {
                _nodes.ElementAt(iB).Child2 = iE;
                _nodes.ElementAt(iA).Child1 = iD;
                _nodes.ElementAt(iD).Parent = iA;
                _nodes.ElementAt(iA).Aabb = MergeAABB(_nodes[iC].Aabb, _nodes[iD].Aabb);
                _nodes.ElementAt(iB).Aabb = MergeAABB(_nodes[iA].Aabb, _nodes[iE].Aabb);
                _nodes.ElementAt(iA).Height = 1 + Math.Max(_nodes[iC].Height, _nodes[iD].Height);
                _nodes.ElementAt(iB).Height = 1 + Math.Max(_nodes[iA].Height, _nodes[iE].Height);
            }
            return iB;
        }

        public void Dispose()
        {
            if (_nodes.IsCreated)
                _nodes.Dispose();
        }
    }
}
