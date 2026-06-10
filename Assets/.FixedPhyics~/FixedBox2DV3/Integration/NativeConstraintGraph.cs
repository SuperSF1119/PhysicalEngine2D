using System;
using Unity.Collections;

namespace FixedBox2DV3.Integration.ECS
{
    /// <summary>
    /// Burst-compatible constraint graph for parallel contact solving.
    /// 11 regular colors + 1 overflow. Bodies are assigned to colors via first-fit:
    /// a contact goes into the first color where neither body is already claimed.
    /// </summary>
    public struct NativeConstraintGraph : IDisposable
    {
        public const int REGULAR_COLORS = 11;
        public const int OVERFLOW_INDEX = 11;
        public const int TOTAL_COLORS = 12;

        /// <summary>Contact slot indices assigned to each color.</summary>
        public NativeArray<NativeList<int>> ContactSlots;

        /// <summary>Per-color bitset tracking which body slots are "claimed".</summary>
        public NativeArray<NativeBitArray> BodySets;

        int _bodyCapacity;

        public NativeConstraintGraph(int bodyCapacity, Allocator allocator)
        {
            _bodyCapacity = bodyCapacity;
            ContactSlots = new NativeArray<NativeList<int>>(TOTAL_COLORS, allocator);
            BodySets = new NativeArray<NativeBitArray>(TOTAL_COLORS, allocator);

            for (int i = 0; i < TOTAL_COLORS; i++)
            {
                ContactSlots[i] = new NativeList<int>(64, allocator);
                BodySets[i] = new NativeBitArray(bodyCapacity, allocator);
            }
        }

        /// <summary>
        /// Assign a contact to the first available color.
        /// Returns the color index (0..11). Overflow is guaranteed to accept.
        /// </summary>
        public int AssignContact(int contactSlot, int bodySlotA, int bodySlotB)
        {
            int maxBodySlot = Math.Max(bodySlotA, bodySlotB);
            if (maxBodySlot >= 0)
                EnsureBodyCapacity(maxBodySlot + 1);

            for (int c = 0; c < REGULAR_COLORS; c++)
            {
                bool aFree = bodySlotA < 0 || !BodySets[c].IsSet(bodySlotA);
                bool bFree = bodySlotB < 0 || !BodySets[c].IsSet(bodySlotB);
                if (aFree && bFree)
                {
                    if (bodySlotA >= 0)
                        BodySets[c].Set(bodySlotA, true);
                    if (bodySlotB >= 0)
                        BodySets[c].Set(bodySlotB, true);
                    ContactSlots[c].Add(contactSlot);
                    return c;
                }
            }

            ContactSlots[OVERFLOW_INDEX].Add(contactSlot);
            return OVERFLOW_INDEX;
        }

        /// <summary>
        /// Remove a contact from its assigned color.
        /// </summary>
        public void RemoveContact(int contactSlot, int colorIndex, int bodySlotA, int bodySlotB)
        {
            var slots = ContactSlots[colorIndex];
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == contactSlot)
                {
                    slots.RemoveAtSwapBack(i);
                    break;
                }
            }

            if (colorIndex < REGULAR_COLORS)
            {
                if (bodySlotA >= 0 && bodySlotA < _bodyCapacity)
                    BodySets[colorIndex].Set(bodySlotA, false);
                if (bodySlotB >= 0 && bodySlotB < _bodyCapacity)
                    BodySets[colorIndex].Set(bodySlotB, false);
            }
        }

        /// <summary>Clear all colors for a new frame.</summary>
        public void Clear()
        {
            for (int c = 0; c < TOTAL_COLORS; c++)
            {
                ContactSlots[c].Clear();
                BodySets[c].Clear();
            }
        }

        /// <summary>Get the number of contacts in a specific color.</summary>
        public int GetColorContactCount(int colorIndex) => ContactSlots[colorIndex].Length;

        void EnsureBodyCapacity(int requiredCapacity)
        {
            if (requiredCapacity <= _bodyCapacity)
                return;

            int newCapacity = Math.Max(requiredCapacity, _bodyCapacity * 2);
            for (int c = 0; c < TOTAL_COLORS; c++)
            {
                var oldBits = BodySets[c];
                var newBits = new NativeBitArray(newCapacity, Allocator.Persistent);
                for (int i = 0; i < _bodyCapacity; i++)
                {
                    if (oldBits.IsSet(i))
                        newBits.Set(i, true);
                }
                oldBits.Dispose();
                BodySets[c] = newBits;
            }
            _bodyCapacity = newCapacity;
        }

        public void Dispose()
        {
            if (ContactSlots.IsCreated)
            {
                for (int c = 0; c < TOTAL_COLORS; c++)
                {
                    if (ContactSlots[c].IsCreated) ContactSlots[c].Dispose();
                    if (BodySets[c].IsCreated) BodySets[c].Dispose();
                }
                ContactSlots.Dispose();
                BodySets.Dispose();
            }
        }
    }
}
