using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    public class ConstraintGraph
    {
        public GraphColor[] Colors = new GraphColor[Core.GraphColorCount];

        static ConstraintGraph()
        {
            Debug.Assert(Core.GraphColorCount == 12, "graph color count assumed to be 12");
        }

        public ConstraintGraph(int bodyCapacity)
        {
            Debug.Assert(Core.GraphColorCount >= 2, "must have at least two constraint graph colors");
            Debug.Assert(Core.OverflowIndex == Core.GraphColorCount - 1, "bad over flow index");

            bodyCapacity = Math.Max(bodyCapacity, 8);

            for (var i = 0; i < Core.OverflowIndex; ++i)
            {
                Colors[i] = new GraphColor(bodyCapacity);
            }

            Colors[Core.OverflowIndex] = new GraphColor();
        }

        public void DestroyGraph()
        {
            for (var i = 0; i < Core.GraphColorCount; ++i)
            {
                var color = Colors[i];
                Debug.Assert(i != Core.OverflowIndex || color.BodySet == null);

                color.BodySet = null!;
                color.Contacts = null!;
                color.Joints = null!;
            }
        }

        public void PrepareColoring(int bodyCapacity)
        {
            for (int i = 0; i < Core.OverflowIndex; i++)
            {
                Colors[i].Contacts.Count = 0;
                Colors[i].BodySet.SetBitCountAndClear(bodyCapacity);
            }
            Colors[Core.OverflowIndex].Contacts.Count = 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int AssignContactColor(int bodySimIndexA, int bodySimIndexB)
        {
            for (int i = 0; i < Core.OverflowIndex; i++)
            {
                var bodySet = Colors[i].BodySet;
                bool aUsed = bodySimIndexA != Core.NullIndex && bodySet.GetBit(bodySimIndexA);
                bool bUsed = bodySimIndexB != Core.NullIndex && bodySet.GetBit(bodySimIndexB);

                if (!aUsed && !bUsed)
                {
                    if (bodySimIndexA != Core.NullIndex)
                        bodySet.SetBitGrow(bodySimIndexA);
                    if (bodySimIndexB != Core.NullIndex)
                        bodySet.SetBitGrow(bodySimIndexB);
                    return i;
                }
            }
            return Core.OverflowIndex;
        }
    }
}
