using System;
using Box2DSharp.Common;
using System.Runtime.InteropServices;

namespace FixedBox2DV3
{
    /// <summary>
    /// A begin touch event is generated when two shapes begin touching.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ContactBeginTouchEvent
    {
        /// Id of the first shape
        public ShapeId ShapeIdA;

        /// Id of the second shape
        public ShapeId ShapeIdB;

        public ContactBeginTouchEvent(ShapeId shapeIdA, ShapeId shapeIdB)
        {
            ShapeIdA = shapeIdA;
            ShapeIdB = shapeIdB;
        }
    }

    /// <summary>
    /// An end touch event is generated when two shapes stop touching.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ContactEndTouchEvent
    {
        /// Id of the first shape
        public ShapeId ShapeIdA;

        /// Id of the second shape
        public ShapeId ShapeIdB;

        public ContactEndTouchEvent(ShapeId shapeIdA, ShapeId shapeIdB)
        {
            ShapeIdA = shapeIdA;
            ShapeIdB = shapeIdB;
        }
    }

    /// <summary>
    /// A hit touch event is generated when two shapes collide with a speed faster than the hit speed threshold.
    /// 当两个形状碰撞的速度快于碰撞速度阈值时，就会产生碰撞触碰事件
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ContactHitEvent
    {
        /// Id of the first shape
        public ShapeId ShapeIdA;

        /// Id of the second shape
        public ShapeId ShapeIdB;

        /// Point where the shapes hit
        public FVector2 Point;

        /// Normal vector pointing from shape A to shape B
        public FVector2 Normal;

        /// The speed the shapes are approaching. Always positive. Typically in meters per second.
        public FP ApproachSpeed;

        public ContactHitEvent(ShapeId shapeIdA, ShapeId shapeIdB, FVector2 point, FVector2 normal, FP approachSpeed)
        {
            ShapeIdA = shapeIdA;
            ShapeIdB = shapeIdB;
            Point = point;
            Normal = normal;
            ApproachSpeed = approachSpeed;
        }
    }

    /// Contact events are buffered in the Box2D world and are available
    /// as event arrays after the time step is complete.
    /// Note: these may become invalid if bodies and/or shapes are destroyed
    [StructLayout(LayoutKind.Sequential)]
    public struct ContactEvents
    {
        /// Array of begin touch events
        public Memory<ContactBeginTouchEvent> BeginEvents;

        /// Array of end touch events
        public Memory<ContactEndTouchEvent> EndEvents;

        /// Array of hit events
        public Memory<ContactHitEvent> HitEvents;

        /// Number of begin touch events
        public int BeginCount;

        /// Number of end touch events
        public int EndCount;

        /// Number of hit events
        public int HitCount;

        public ContactEvents(Memory<ContactBeginTouchEvent> beginEvents, Memory<ContactEndTouchEvent> endEvents, Memory<ContactHitEvent> hitEvents, int beginCount, int endCount, int hitCount)
        {
            BeginEvents = beginEvents;
            EndEvents = endEvents;
            HitEvents = hitEvents;
            BeginCount = beginCount;
            EndCount = endCount;
            HitCount = hitCount;
        }
    }
}
