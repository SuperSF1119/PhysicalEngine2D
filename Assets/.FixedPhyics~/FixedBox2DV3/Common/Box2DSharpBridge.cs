using System;
using Box2DSharp.Common;

namespace Box2DSharp
{
    public delegate bool TreeQueryCallbackFcn(int proxyId, int userData, object context);
    public delegate FP TreeRayCastCallbackFcn(ref RayCastInput input, int proxyId, int userData, object context);
    public delegate FP TreeShapeCastCallbackFcn(ref ShapeCastInput input, int proxyId, int userData, object context);

    public struct ShapeCastInput
    {
        public RayCastInput RayInput;
        public FP Radius;
    }

    public struct RayCastInput
    {
        public FVector2 Origin;
        public FVector2 Translation;
        public FP MaxFraction;

        public RayCastInput(FVector2 origin, FVector2 translation, FP maxFraction)
        {
            Origin = origin;
            Translation = translation;
            MaxFraction = maxFraction;
        }
    }

    /// <summary>
    /// FP-native DynamicTree for deterministic BroadPhase.
    /// Uses FVector2 / FixedBox2DV3.AABB throughout — no float conversion.
    /// </summary>
    public class DynamicTree
    {
        private int _nodeCount;
        private int _nodeCapacity;
        private int _freeList;
        private int _root = NullNode;
        private TreeNode[] _nodes;

        private const int NullNode = -1;
        private const int InitialCapacity = 16;
        private int[] _queryStack = new int[256];

        private struct TreeNode
        {
            public FixedBox2DV3.AABB Aabb;
            public ulong CategoryBits;
            public int UserData;
            public int Parent;
            public int Child1;
            public int Child2;
            public int Height;
            public bool Moved;

            public bool IsLeaf => Child1 == NullNode;
        }

        public DynamicTree()
        {
            _nodeCapacity = InitialCapacity;
            _nodes = new TreeNode[_nodeCapacity];
            for (int i = 0; i < _nodeCapacity - 1; i++)
            {
                _nodes[i].Parent = i + 1;
                _nodes[i].Height = -1;
                _nodes[i].Child1 = NullNode;
                _nodes[i].Child2 = NullNode;
            }
            _nodes[_nodeCapacity - 1].Parent = NullNode;
            _nodes[_nodeCapacity - 1].Height = -1;
            _nodes[_nodeCapacity - 1].Child1 = NullNode;
            _nodes[_nodeCapacity - 1].Child2 = NullNode;
            _freeList = 0;
            _nodeCount = 0;
        }

        public void Destroy()
        {
            _nodes = null;
            _root = NullNode;
            _nodeCount = 0;
        }

        private int AllocateNode()
        {
            if (_freeList == NullNode)
            {
                int oldCapacity = _nodeCapacity;
                _nodeCapacity *= 2;
                Array.Resize(ref _nodes, _nodeCapacity);
                for (int i = oldCapacity; i < _nodeCapacity - 1; i++)
                {
                    _nodes[i].Parent = i + 1;
                    _nodes[i].Height = -1;
                    _nodes[i].Child1 = NullNode;
                    _nodes[i].Child2 = NullNode;
                }
                _nodes[_nodeCapacity - 1].Parent = NullNode;
                _nodes[_nodeCapacity - 1].Height = -1;
                _nodes[_nodeCapacity - 1].Child1 = NullNode;
                _nodes[_nodeCapacity - 1].Child2 = NullNode;
                _freeList = oldCapacity;
            }
            int nodeId = _freeList;
            _freeList = _nodes[nodeId].Parent;
            _nodes[nodeId].Parent = NullNode;
            _nodes[nodeId].Child1 = NullNode;
            _nodes[nodeId].Child2 = NullNode;
            _nodes[nodeId].Height = 0;
            _nodes[nodeId].Moved = false;
            _nodeCount++;
            return nodeId;
        }

        private void FreeNode(int nodeId)
        {
            _nodes[nodeId].Parent = _freeList;
            _nodes[nodeId].Height = -1;
            _freeList = nodeId;
            _nodeCount--;
        }

        public int CreateProxy(FixedBox2DV3.AABB aabb, ulong categoryBits, int userData)
        {
            int proxyId = AllocateNode();
            _nodes[proxyId].Aabb = aabb;
            _nodes[proxyId].CategoryBits = categoryBits;
            _nodes[proxyId].UserData = userData;
            _nodes[proxyId].Moved = true;

            InsertLeaf(proxyId);
            return proxyId;
        }

        public void DestroyProxy(int proxyId)
        {
            RemoveLeaf(proxyId);
            FreeNode(proxyId);
        }

        public bool MoveProxy(int proxyId, FixedBox2DV3.AABB aabb)
        {
            RemoveLeaf(proxyId);
            _nodes[proxyId].Aabb = aabb;
            InsertLeaf(proxyId);
            _nodes[proxyId].Moved = true;
            return true;
        }

        public void Rebuild(bool fullBuild)
        {
        }

        private void InsertLeaf(int leaf)
        {
            if (_root == NullNode)
            {
                _root = leaf;
                _nodes[_root].Parent = NullNode;
                return;
            }

            int sibling = _root;
            int oldParent = _nodes[sibling].Parent;
            int newParent = AllocateNode();
            _nodes[newParent].Parent = oldParent;
            _nodes[newParent].Aabb = Union(_nodes[sibling].Aabb, _nodes[leaf].Aabb);
            _nodes[newParent].Height = _nodes[sibling].Height + 1;
            _nodes[newParent].Child1 = sibling;
            _nodes[newParent].Child2 = leaf;
            _nodes[sibling].Parent = newParent;
            _nodes[leaf].Parent = newParent;

            if (oldParent != NullNode)
            {
                if (_nodes[oldParent].Child1 == sibling)
                    _nodes[oldParent].Child1 = newParent;
                else
                    _nodes[oldParent].Child2 = newParent;
            }
            else
            {
                _root = newParent;
            }
        }

        private void RemoveLeaf(int leaf)
        {
            if (leaf == _root)
            {
                _root = NullNode;
                return;
            }

            int parent = _nodes[leaf].Parent;
            int grandParent = _nodes[parent].Parent;
            int sibling = _nodes[parent].Child1 == leaf ? _nodes[parent].Child2 : _nodes[parent].Child1;

            if (grandParent != NullNode)
            {
                if (_nodes[grandParent].Child1 == parent)
                    _nodes[grandParent].Child1 = sibling;
                else
                    _nodes[grandParent].Child2 = sibling;
                _nodes[sibling].Parent = grandParent;
            }
            else
            {
                _root = sibling;
                _nodes[sibling].Parent = NullNode;
            }

            FreeNode(parent);
        }

        public FixedBox2DV3.AABB GetAABB(int proxyId) => _nodes[proxyId].Aabb;

        public int GetUserData(int proxyId) => _nodes[proxyId].UserData;

        public bool WasMoved(int proxyId) => _nodes[proxyId].Moved;

        public void ClearMoved(int proxyId) => _nodes[proxyId].Moved = false;

        public void Query(FixedBox2DV3.AABB aabb, ulong maskBits, TreeQueryCallbackFcn callback, object context)
        {
            if (_root == NullNode) return;

            var stack = _queryStack;
            int sp = 0;
            stack[sp++] = _root;

            while (sp > 0)
            {
                int nodeId = stack[--sp];
                if (nodeId == NullNode) continue;
                ref var node = ref _nodes[nodeId];

                if (!FixedBox2DV3.AABB.Overlaps(aabb, node.Aabb)) continue;

                if (node.IsLeaf)
                {
                    if ((node.CategoryBits & maskBits) != 0)
                    {
                        bool proceed = callback(nodeId, node.UserData, context);
                        if (!proceed) return;
                    }
                }
                else
                {
                    if (sp + 2 > stack.Length)
                    {
                        Array.Resize(ref _queryStack, stack.Length * 2);
                        stack = _queryStack;
                    }
                    stack[sp++] = node.Child1;
                    stack[sp++] = node.Child2;
                }
            }
        }

        public void RayCast(ref RayCastInput input, ulong maskBits, TreeRayCastCallbackFcn callback, object context)
        {
            if (_root == NullNode) return;

            var stack = _queryStack;
            int sp = 0;
            stack[sp++] = _root;

            while (sp > 0)
            {
                int nodeId = stack[--sp];
                if (nodeId == NullNode) continue;
                ref var node = ref _nodes[nodeId];

                if (node.IsLeaf)
                {
                    if ((node.CategoryBits & maskBits) != 0)
                    {
                        FP value = callback(ref input, nodeId, node.UserData, context);
                        if (value == FP.Zero) return;
                        if (value > FP.Zero) input.MaxFraction = value;
                    }
                }
                else
                {
                    if (sp + 2 > stack.Length)
                    {
                        Array.Resize(ref _queryStack, stack.Length * 2);
                        stack = _queryStack;
                    }
                    stack[sp++] = node.Child1;
                    stack[sp++] = node.Child2;
                }
            }
        }

        private static FixedBox2DV3.AABB Union(FixedBox2DV3.AABB a, FixedBox2DV3.AABB b)
        {
            return new FixedBox2DV3.AABB(
                new FVector2(FP.Min(a.LowerBound.X, b.LowerBound.X), FP.Min(a.LowerBound.Y, b.LowerBound.Y)),
                new FVector2(FP.Max(a.UpperBound.X, b.UpperBound.X), FP.Max(a.UpperBound.Y, b.UpperBound.Y)));
        }
    }
}
