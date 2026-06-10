using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace FixedBox2DV3
{
    public struct B2SetItem
    {
        public ulong Key;

        public uint Hash;
    }

    public class B2HashSet
    {
        public B2SetItem[] Items;

        public int Capacity;

        public int Count;

        public B2HashSet(int capacity)
        {
            Capacity = capacity > 16 ? BitTool.RoundUpPowerOf2(capacity) : 16;

            Count = 0;
            Items = B2ArrayPool<B2SetItem>.Shared.Rent(capacity);
            Array.Clear(Items, 0, Items.Length);
        }

        public void DestroySet()
        {
            B2ArrayPool<B2SetItem>.Shared.Return(Items);
            Items = null!;
            Count = 0;
            Capacity = 0;
        }

        public void ClearSet()
        {
            Count = 0;
            Array.Clear(Items, 0, Items.Length);
        }

        public static uint KeyHash(ulong key)
        {
            ulong h = key;
            h ^= h >> 33;
            h *= 0xff51afd7ed558ccdL;
            h ^= h >> 33;
            h *= 0xc4ceb9fe1a85ec53L;
            h ^= h >> 33;

            return (uint)h;
        }

        public int FindSlot(ulong key, uint hash)
        {
            int capacity = Capacity;
            int index = (int)(hash & (capacity - 1));
            var items = Items;
            while (items[index].Hash != 0 && items[index].Key != key)
            {
                index = (index + 1) & (capacity - 1);
            }

            return index;
        }

        public void AddKeyHaveCapacity(ulong key, uint hash)
        {
            int index = FindSlot(key, hash);
            var items = Items;
            Debug.Assert(items[index].Hash == 0);
            ref var item = ref items[index];
            item.Key = key;
            item.Hash = hash;
            Count += 1;
        }

        public void GrowTable()
        {
            var oldCount = Count;

            var oldCapacity = Capacity;
            var oldItems = Items;

            Count = 0;

            Capacity = 2 * oldCapacity;
            Items = B2ArrayPool<B2SetItem>.Shared.Rent(Capacity);
            Array.Clear(Items, 0, Items.Length);

            for (uint i = 0; i < oldCapacity; ++i)
            {
                B2SetItem item = oldItems[i];
                if (item.Hash == 0)
                {
                    continue;
                }

                AddKeyHaveCapacity(item.Key, item.Hash);
            }

            Debug.Assert(Count == oldCount);
            B2ArrayPool<B2SetItem>.Shared.Return(oldItems);
        }

        public bool ContainsKey(int key) => ContainsKey((ulong)key);

        public bool ContainsKey(ulong key)
        {
            Debug.Assert(key != 0);
            uint hash = KeyHash(key);
            int index = FindSlot(key, hash);
            return Items[index].Key == key;
        }

        public int GetHashSetBytes()
        {
            return Capacity * Marshal.SizeOf<B2SetItem>();
        }

        public bool AddKey(int key) => AddKey((ulong)key);

        public bool AddKey(ulong key)
        {
            Debug.Assert(key != 0);

            uint hash = KeyHash(key);
            Debug.Assert(hash != 0);

            int index = FindSlot(key, hash);
            if (Items[index].Hash != 0)
            {
                Debug.Assert(Items[index].Hash == hash && Items[index].Key == key);
                return true;
            }

            if (2 * Count >= Capacity)
            {
                GrowTable();
            }

            AddKeyHaveCapacity(key, hash);
            return false;
        }

        public bool RemoveKey(int key) => RemoveKey((ulong)key);

        public bool RemoveKey(ulong key)
        {
            uint hash = KeyHash(key);
            int i = FindSlot(key, hash);
            var items = Items;
            ref var item = ref items[i];
            if (item.Hash == 0)
            {
                return false;
            }

            item.Key = 0;
            item.Hash = 0;

            Debug.Assert(Count > 0);
            Count -= 1;

            int j = i;
            var capacity = Capacity;
            for (;;)
            {
                j = (j + 1) & (capacity - 1);
                if (items[j].Hash == 0)
                {
                    break;
                }

                int k = (int)(items[j].Hash & (capacity - 1));

                if (i <= j)
                {
                    if (i < k && k <= j)
                    {
                        continue;
                    }
                }
                else
                {
                    if (i < k || k <= j)
                    {
                        continue;
                    }
                }

                items[i] = items[j];

                ref var itemJ = ref items[j];
                itemJ.Key = 0;
                itemJ.Hash = 0;

                i = j;
            }

            return true;
        }
    }
}
