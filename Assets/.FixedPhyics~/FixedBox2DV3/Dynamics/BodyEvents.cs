using System;
using System.Runtime.InteropServices;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    /// Body move events triggered when a body moves.
    /// Triggered when a body moves due to simulation. Not reported for bodies moved by the user.
    /// This also has a flag to indicate that the body went to sleep so the application can also
    /// sleep that actor/entity/object associated with the body.
    /// On the other hand if the flag does not indicate the body went to sleep then the application
    /// can treat the actor/entity/object associated with the body as awake.
    /// This is an efficient way for an application to update game object transforms rather than
    /// calling functions such as b2Body_GetTransform() because this data is delivered as a contiguous array
    /// and it is only populated with bodies that have moved.
    /// @note If sleeping is disabled all dynamic and kinematic bodies will trigger move events.
    [StructLayout(LayoutKind.Sequential)]
    public struct BodyMoveEvent
    {
        public Transform Transform;

        public BodyId BodyId;

        public object? UserData;

        public bool FellAsleep;
    }

    /// Body events are buffered in the Box2D world and are available
    /// as event arrays after the time step is complete.
    /// Note: this data becomes invalid if bodies are destroyed
    [StructLayout(LayoutKind.Sequential)]
    public struct BodyEvents
    {
        /// Array of move events
        public Memory<BodyMoveEvent> MoveEvents;

        /// Number of move events
        public int MoveCount;

        public BodyEvents(Memory<BodyMoveEvent> moveEvents, int moveCount)
        {
            MoveEvents = moveEvents;
            MoveCount = moveCount;
        }
    }
}
