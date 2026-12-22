# Runtime Execution Delta

## ADDED Requirements

### Requirement: 新移动任务清除旧任务终态

`UnitHelper.MoveToTask` 开始新任务时 SHALL 移除该实体上已有的 `MoveTaskState`；新任务完成前 MUST NOT 向调用方暴露上一个任务的 `completed` 或 `cancelled` 终态。旧任务的 `MoveCommand`/`MoveContinuation` 由既有替换规则处理。

#### Scenario: 已完成任务后再次发起任务
- **WHEN** 单位上一个 `MoveToTask` 已完成（或已取消），再次调用 `UnitHelper.MoveToTask`
- **THEN** 新任务完成前单位没有 `MoveTaskState`
- **AND** 新移动命令与 `ExecuteTask` 后续存在，到达后状态变为 `completed`

### Requirement: 无效玩家名称不产生重复原生同步异常

`PlayerHelper.SetName` SHALL 拒绝 null 名称且 MUST NOT 写入 `PlayerNative.name` 或 `PlayerDirty`。`PlayerNativeSyncSystem` 遇到已存在的 null 名称时 MUST NOT 调用 `JassApi.SetPlayerName`，SHALL 跳过该字段并清除该玩家的 `PlayerDirty`，继续处理其余字段与其他玩家。

#### Scenario: SetName 传入 null
- **WHEN** 调用 `PlayerHelper.SetName(ref player, null)`
- **THEN** 抛出 `ArgumentNullException`，`PlayerDirty` 不因本次调用新增

#### Scenario: 已存在 null 名称玩家参与同步
- **WHEN** 一个 `PlayerNative` 实体名称为 null 且带 `PlayerDirtyFlags.Name` 进入 `PlayerNativeSyncSystem`
- **THEN** 不同步玩家名称、不抛异常、dirty 标记被清除，其他玩家和字段继续同步

### Requirement: 无效特效模型不阻塞原生特效同步

`EffectHelper.CreatePosition` 与 `EffectHelper.CreateAttached` SHALL 拒绝 null、空或空白模型并在创建实体前抛出 `ArgumentException`。`EffectNativeSystem` 遇到 `EffectBase.model` 为 null/空白时 MUST NOT 调用原生特效函数，SHALL 按零句柄回收该特效实体，并继续处理同轮其余特效。

#### Scenario: 空模型直接进入原生特效系统
- **WHEN** 一个 `EffectBase { model = null }` 实体存在于场景并进入 `EffectNativeSystem`
- **THEN** 不调用 `AddSpecialEffect*`、不抛出异常，实体被删除
- **AND** 同轮其他有效或无效特效仍正常处理
