# RandomCollision1000VisualTest 调用时序图

逻辑起点: [RandomCollision1000VisualTest.cs](../Tests/PlayMode/RandomCollision1000VisualTest.cs) -> [RandomCollision1000VisualTest](RandomCollision1000VisualTest.md)

```mermaid
sequenceDiagram
    participant Unity as Unity Test Runner
    participant Test as RandomCollision1000VisualTest
    participant World as PhysicsWorld
    participant ECS as EcsWorld
    participant Broad as BroadPhase
    participant Narrow as NarrowPhase
    participant Solver as Solver
    Unity->>Test: SetUp()
    Test->>Test: CreateCamera(); CreateStatsText()
    Unity->>Test: Visual_10RandomBasicShapes_NoGravity_RunsUntilStopped()
    Test->>Test: CreatePhysicsWorld()
    Test->>World: PhysicsWorld.CreateInPlace(ref _world, settings)
    World->>World: allocate stores, broadphase, narrowphase, events
    Test->>Test: CreateCellGrid(); CreateBounds(); CreateRandomBodies()
    loop BodyCount
        Test->>ECS: CreateEntity(signature)
        Test->>ECS: SetComponent(PhysTransform/PhysMotion/ShapeGeo/...)
        Test->>World: CreateShape(entityIndex, slotIndex, ...)
    end
    Test->>Test: InitializeTraceDocument()
    loop each rendered frame
        Test->>Test: DumpInvalidRotations("PreStep")
        Test->>World: Step(Dt)
        World->>Broad: update cell BVH and broadphase pair buffers
        Broad->>Narrow: provide CellNarrowBuffer candidates
        Narrow->>World: write CellContactOutput and CellSensorOutput
        World->>Solver: solve contacts, joints, body integration
        Test->>Test: WriteTraceSnapshotIfNeeded(); LogCellBodyCountsIfNeeded()
        Test->>Test: KeepBodiesInsideRegion(); SyncVisuals(); UpdateStatsText()
        Test-->>Unity: yield return null
    end
    Unity->>Test: TearDown()
    Test->>World: Dispose()
```

## 内部引用

- [RandomCollision1000VisualTest](RandomCollision1000VisualTest.md)
- [PhysicsWorld](PhysicsWorld.md)
- [PhysicsSettings](PhysicsSettings.md)
- EcsWorld (CustomECS, external to Assets/NewFixedPhysics)
- [CellNarrowBuffer](CellNarrowBuffer.md)
- [CellContactOutput](CellContactOutput.md)
- [CellSensorOutput](CellSensorOutput.md)

## 伪代码

1. SetUp 清理测试状态，创建相机和统计文本。
2. UnityTest 创建 PhysicsWorld，根据配置修正 Grid。
3. 按 BodyCount 创建 ECS entity，写入 body 组件、shape geometry、shape metadata。
4. 每帧调用 PhysicsWorld.Step(Dt)，然后读取 broadphase/narrowphase 输出并同步可视化。
5. TearDown 写完 trace 文档、销毁 Unity 对象并释放 PhysicsWorld。
