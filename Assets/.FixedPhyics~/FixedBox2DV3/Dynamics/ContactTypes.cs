using System;
using System.Diagnostics;
using Box2DSharp.Common;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;

namespace FixedBox2DV3
{
    /// Contacts and determinism
    /// A deterministic simulation requires contacts to exist in the same order in b2Island no matter the thread count.
    /// The order must reproduce from run to run. This is necessary because the Gauss-Seidel constraint solver is order dependent.
    [Flags]
    public enum ContactFlags
    {
        // Set when the solid shapes are touching.
        ContactTouchingFlag = 0x00000001,

        // Contact has a hit event
        ContactHitEventFlag = 0x00000002,

        // One of the shapes is a sensor
        ContactSensorFlag = 0x0000004,

        // Set when a sensor is touching
        ContactSensorTouchingFlag = 0x00000008,

        // This contact wants sensor events
        ContactEnableSensorEvents = 0x00000010,

        // This contact wants contact events
        ContactEnableContactEvents = 0x00000020,
    }

    /// <summary>
    /// Shifted to be distinct from b2ContactFlags
    /// </summary>
    [Flags]
    public enum ContactSimFlags
    {
        /// <summary>
        /// Set when the shapes are touching, including sensors
        /// </summary>
        TouchingFlag = 0x00010000,

        /// <summary>
        /// This contact no longer has overlapping AABBs
        /// </summary>
        Disjoint = 0x00020000,

        /// <summary>
        /// This contact started touching
        /// </summary>
        StartedTouching = 0x00040000,

        /// <summary>
        /// This contact stopped touching
        /// </summary>
        StoppedTouching = 0x00080000,

        /// <summary>
        /// This contact has a hit event
        /// </summary>
        EnableHitEvent = 0x00100000,

        /// <summary>
        /// This contact wants pre-solve events
        /// </summary>
        EnablePreSolveEvents = 0x00200000,
    }

    /// <summary>
    /// A contact edge is used to connect bodies and contacts together
    /// in a contact graph where each body is a node and each contact
    /// is an edge. A contact edge belongs to a doubly linked list
    /// maintained in each attached body. Each contact has two contact
    /// edges, one for each attached body.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ContactEdge
    {
        public int BodyId;
        public int PrevKey;
        public int NextKey;
    }

    /// The contact data for two shapes. By convention the manifold normal points
    /// from shape A to shape B.
    [StructLayout(LayoutKind.Sequential)]
    public struct ContactData
    {
        public ShapeId ShapeIdA;
        public ShapeId ShapeIdB;
        public Manifold Manifold;

        public ContactData(ShapeId shapeIdA, ShapeId shapeIdB, Manifold manifold)
        {
            ShapeIdA = shapeIdA;
            ShapeIdB = shapeIdB;
            Manifold = manifold;
        }
    }

    /// <summary>
    /// ContactConstraintFPW4 is defined in ContactSolver.cs (4-wide FP SIMD constraint).
    /// </summary>

    /// <summary>
    /// This holds constraints that cannot fit the graph color limit. This happens when a single dynamic body
    /// is touching many other bodies.
    /// </summary>
    public class GraphColor
    {
        /// <summary>
        /// This bitset is indexed by bodyId so this is over-sized to encompass static bodies
        /// however I never traverse these bits or use the bit count for anything
        /// This bitset is unused on the overflow color.
        /// </summary>
        public BitSet BodySet;

        public ContactArray Contacts;

        /// <summary>
        /// Placeholder until JointSim is ported.
        /// </summary>
        public JointArray Joints;

        public B2Array<ContactConstraintFPW4> ContactConstraints;

        public B2Array<ContactConstraint> OverflowConstraints;

        public GraphColor()
        {
            Contacts = new ContactArray(64);
            Joints = new JointArray();
            ContactConstraints = new B2Array<ContactConstraintFPW4>(32);
            OverflowConstraints = new B2Array<ContactConstraint>(32);
            BodySet = null!;
        }

        public GraphColor(int bodyCapacity)
        {
            Contacts = new ContactArray(64);
            Joints = new JointArray();
            ContactConstraints = new B2Array<ContactConstraintFPW4>(32);
            OverflowConstraints = new B2Array<ContactConstraint>(32);
            BodySet = new BitSet(bodyCapacity);
            BodySet.SetBitCountAndClear(bodyCapacity);
        }
    }

    /// <summary>
    /// ContactArray extends B2Array with AddContact/RemoveContact for ContactSim.
    /// All Data slots are pre-filled with ContactSim instances so that
    /// AddContact never triggers heap allocation at runtime.
    /// </summary>
    public class ContactArray : B2Array<ContactSim>
    {
        public ContactArray() { FillNullSlots(); }

        public ContactArray(int capacity) : base(capacity) { FillNullSlots(); }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void FillNullSlots()
        {
            var d = Data;
            for (int i = 0; i < d.Length; i++)
                if (d[i] == null)
                    d[i] = new ContactSim();
        }

        public new void EnsureCapacity()
        {
            if (Capacity == 0)
            {
                Debug.Assert(Count == 0);
                Capacity = Core.InitialCapacity;
                Data = B2ArrayPool<ContactSim>.Shared.Rent(Capacity);
                Count = 0;
                FillNullSlots();
            }
            else if (Count == Capacity)
            {
                Capacity = 2 * Capacity;
                B2ArrayPool<ContactSim>.Shared.Resize(ref Data, Capacity);
                FillNullSlots();
            }
        }

        public new void Grow()
        {
            Debug.Assert(Capacity == Count);
            var newCapacity = Capacity + (Capacity >> 1);
            newCapacity = newCapacity >= 2 ? newCapacity : 2;
            B2ArrayPool<ContactSim>.Shared.Resize(ref Data, newCapacity);
            Capacity = newCapacity;
            FillNullSlots();
        }

        public new void Resize(int count)
        {
            if (Capacity >= count)
            {
                Count = count;
                return;
            }
            var newCapacity = count + (count >> 1);
            newCapacity = newCapacity >= 2 ? newCapacity : 2;
            B2ArrayPool<ContactSim>.Shared.Resize(ref Data, newCapacity);
            Capacity = newCapacity;
            Count = count;
            FillNullSlots();
        }

        public ContactSim AddContact()
        {
            EnsureCapacity();
            var element = Data[Count];
            Count += 1;
            return element;
        }

        public int RemoveContact(int index)
        {
            Debug.Assert(0 <= index && index < Count);
            if (index < Count - 1)
            {
                var removed = Count - 1;
                (Data[index], Data[removed]) = (Data[removed], Data[index]);
                Data[removed].Reset();
                Count -= 1;
                return removed;
            }

            Count -= 1;
            return Core.NullIndex;
        }

        public static void ReturnToPool(ContactSim sim)
        {
            if (sim != null) sim.Reset();
        }
    }

    /// <summary>
    /// JointArray placeholder - extends B2Array with AddJoint/RemoveJoint until JointSim is ported.
    /// </summary>
    public class JointArray : B2Array<object>
    {
        public JointArray()
        { }

        public JointArray(int capacity)
            : base(capacity)
        { }

        public object AddJoint()
        {
            EnsureCapacity();
            var element = (object?)Data[Count] ?? new object();
            Data[Count] = element;
            Count += 1;
            return element;
        }

        public int RemoveJoint(int index)
        {
            Debug.Assert(0 <= index && index < Count);
            if (index < Count - 1)
            {
                var removed = Count - 1;
                (Data[index], Data[removed]) = (Data[removed], Data[index]);
                Count -= 1;
                return removed;
            }

            Count -= 1;
            return Core.NullIndex;
        }
    }

    /// <summary>
    /// Extension methods for ContactFlags and ContactSimFlags.
    /// </summary>
    public static class ContactFlagExtensions
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsSet(this ContactSimFlags self, ContactSimFlags flag) => (self & flag) == flag;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsSet(this ContactFlags self, ContactFlags flag) => (self & flag) == flag;
    }
}
