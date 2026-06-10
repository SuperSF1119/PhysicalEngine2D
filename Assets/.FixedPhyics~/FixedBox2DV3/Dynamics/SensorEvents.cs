using System;
using System.Runtime.InteropServices;

namespace FixedBox2DV3
{
    [StructLayout(LayoutKind.Sequential)]
    public struct SensorBeginTouchEvent
    {
        public ShapeId SensorShapeId;
        public ShapeId VisitorShapeId;

        public SensorBeginTouchEvent(ShapeId sensorShapeId, ShapeId visitorShapeId)
        {
            SensorShapeId = sensorShapeId;
            VisitorShapeId = visitorShapeId;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SensorEndTouchEvent
    {
        public ShapeId SensorShapeId;
        public ShapeId VisitorShapeId;

        public SensorEndTouchEvent(ShapeId sensorShapeId, ShapeId visitorShapeId)
        {
            SensorShapeId = sensorShapeId;
            VisitorShapeId = visitorShapeId;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SensorEvents
    {
        public Memory<SensorBeginTouchEvent> BeginEvents;
        public Memory<SensorEndTouchEvent> EndEvents;
        public int BeginCount;
        public int EndCount;

        public SensorEvents(Memory<SensorBeginTouchEvent> beginEvents, Memory<SensorEndTouchEvent> endEvents, int beginCount, int endCount)
        {
            BeginEvents = beginEvents;
            EndEvents = endEvents;
            BeginCount = beginCount;
            EndCount = endCount;
        }
    }
}
