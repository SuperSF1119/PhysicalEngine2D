# 方案 B: Unity DOTS ECS 集成指南

## 前提条件

需要安装 Unity Entities 包。在 Package Manager 中添加：

```
com.unity.entities
com.unity.entities.graphics
```

或在 `Packages/manifest.json` 中添加：

```json
{
  "dependencies": {
    "com.unity.entities": "1.3.2",
    "com.unity.entities.graphics": "1.3.2"
  }
}
```

## 安装后

1. 在 `FixedPhyics.asmdef` 中添加 `Unity.Entities` 引用
2. 取消注释 `ECSComponents.cs` 和 `ECSSystems.cs` 中的代码
3. 按文件内的使用说明集成到你的游戏中

## 文件说明

| 文件 | 内容 |
|------|------|
| `ECSComponents.cs` | ECS 组件定义 (IComponentData) |
| `ECSSystems.cs` | ECS 系统：物理步进 + 结果同步 + 力输入 |
