# cast-move-workflow Specification

## Purpose
规定施法与移动的协作语义：移动命令顶替与按 token 对齐的结果消费、走位施法的取消与残留清理、新施法请求对当前施法的替换、效果提交后打断的冷却、死亡单位与施法中移除技能的处理，以及范围内施法的目标坐标。

## Requirements

### Requirement: 顶替只结束旧移动命令

当单位已有某个移动命令的执行状态，而当前 `MoveCommand` 的 token 与之不同时，移动系统 SHALL 以**旧**执行状态的 token 发出 `Overridden` 结果，并 SHALL 只移除旧执行状态。新 `MoveCommand` MUST 保留，并在同一轮继续进行到达与下发判定。

#### Scenario: 原生单位移动中收到新移动命令

- **WHEN** 带原生句柄的单位已下发 token 为 1 的移动，随后写入 token 为 2 的新 `MoveCommand`
- **THEN** 发出的 `Overridden` 结果 token 为 1
- **AND** token 为 2 的 `MoveCommand` 仍存在，并产生 token 为 2 的原生移动请求

### Requirement: 移动结果按 token 对齐消费

`MoveContinuation` SHALL 记录发起它的移动命令 token。施法与任务的移动后续 MUST 只消费 token 相同的 `MoveOutcome`；token 不同的结果 SHALL 被丢弃，后续继续等待。token 为 0 的后续 SHALL 不做校验。

#### Scenario: 遗留到达结果不会触发新施法

- **WHEN** 单位身上残留一个旧的 `Arrived` 结果，随后对超出施法距离的点发起施法
- **THEN** 单位进入 `MovingToCast`，而不是直接进入 `Casting`

### Requirement: 取消走位施法清理全部移动残留

走位施法被取消（受控、外部打断、移动失败、施法者死亡或被新施法替换）时，系统 SHALL 移除该技能的 `MoveContinuation`、该次 `MoveOutcome`，以及原因是施法的 `MoveCommand`、`MoveExecutionState` 与 `MovingTag`。

#### Scenario: 打断后可以再次走位施法

- **WHEN** 单位在 `MovingToCast` 期间被眩晕而取消施法，眩晕结束后再次对远处目标施法
- **THEN** 第二次施法进入 `MovingToCast`，并在到达后进入 `Casting`

#### Scenario: 走位移动被其他命令替换

- **WHEN** 单位在 `MovingToCast` 期间，其施法移动命令被另一个 token 的 `MoveCommand` 替换，或施法后续被移动任务替换
- **THEN** 施法被取消、技能回到 `Ready`，单位不残留 `MovingToCast`
- **AND** 替换方的移动命令与后续保留

### Requirement: 新施法请求结束当前施法

单位已有施法状态时，若新 `CastRequest` 通过全部校验，系统 SHALL 先结束当前施法再开始新施法：走位阶段按取消处理；前摇、引导、后摇阶段按打断处理并触发 `OnInterrupted`。校验未通过的请求 MUST NOT 影响当前施法。

#### Scenario: 前摇中改放另一技能

- **WHEN** 单位正在吟唱技能 A，收到对就绪技能 B 的有效请求
- **THEN** 技能 A 回到 `Ready`，单位进入技能 B 的施法

#### Scenario: 无效请求不打断

- **WHEN** 单位正在吟唱技能 A，收到对冷却中技能 B 的请求
- **THEN** 技能 A 的施法不受影响，请求被移除

### Requirement: 效果已提交后的打断进入冷却

施法被打断时，若效果已经提交（引导阶段或后摇阶段），技能 SHALL 按其冷却值进入冷却，冷却为 0 时回到 `Ready`。前摇阶段效果尚未提交时，打断 SHALL 让技能回到 `Ready` 且不进入冷却。

#### Scenario: 引导被沉默打断

- **WHEN** 冷却为 10 秒的引导技能在引导中被沉默
- **THEN** 技能进入 `Cooldown`，剩余冷却为 10 秒

#### Scenario: 前摇被眩晕打断

- **WHEN** 技能在前摇阶段被眩晕打断
- **THEN** 技能回到 `Ready`，且没有冷却状态

### Requirement: 死亡单位不能施法

拥有生命周期且已死亡的单位，其新的 `CastRequest` SHALL 被拒绝；正在进行的前摇、引导、后摇或走位施法 MUST 在下一次推进时被打断或取消。

#### Scenario: 前摇中死亡

- **WHEN** 单位在前摇阶段死亡
- **THEN** 前摇不提交效果，不扣除消耗，技能回到 `Ready`

### Requirement: 施法中移除技能清理施法状态

技能在被施放期间从单位移除时，系统 SHALL 在解除归属前清理引用该技能的请求、施法、引导与走位状态。技能实体被删除后，施法推进系统 MUST NOT 读取该实体的组件。

#### Scenario: 前摇中销毁技能

- **WHEN** 单位吟唱技能期间该技能被移除并销毁
- **THEN** 单位不再有该技能的施法状态，后续推进不抛异常

### Requirement: 范围内施法使用解析后的目标坐标

对单位目标施法且已在施法距离内时，施法状态记录的目标坐标 SHALL 等于目标单位当前位置，而不是请求里原样携带的坐标。

#### Scenario: 请求坐标为零

- **WHEN** 请求携带 `targetUnit` 且坐标为 (0,0)，目标位于 (100,50) 且在施法距离内
- **THEN** 施法状态的目标坐标为 (100,50)

### Requirement: 单位目标丢失必须结束施法与引导
施法开始时有单位目标的施法，SHALL 在吟唱完成点与引导推进时复查目标。目标实体已删除（`Entity.IsNull`）或 `UnitLifeState.isAlive` 为 false 时，前摇 SHALL 走打断且 MUST NOT 提交效果；引导 SHALL 结束引导状态、触发 `OnInterrupted` 并按既有规则进入冷却。点目标与无目标施法 MUST NOT 受该复查影响。是否带单位目标 SHALL 以施法开始时的快照为准，MUST NOT 用运行中的 `targetUnit.IsNull` 判断，因为目标实体删除后该引用会变成空值。

#### Scenario: 引导中目标死亡
- **WHEN** 单位正在对单位目标引导，且目标 `UnitLifeState.isAlive` 变为 false
- **THEN** 下一轮移除 `ChannelState` 与 `CastState`，技能按 `EnterCooldownOrReady` 收尾，不再触发 `OnChannelTick`

#### Scenario: 引导中目标被删除
- **WHEN** 单位正在对单位目标引导，且目标实体被 `DeleteEntity`
- **THEN** 下一轮同样结束引导与施法状态，行为与目标死亡一致

#### Scenario: 点目标引导不受影响
- **WHEN** 单位在对点施法（施法开始时无单位目标）并进入引导
- **THEN** 不存在目标可丢失，引导按原时长与 tick 继续

### Requirement: 技能挂载与移除行为在两条路径上一致
技能装配与移除 SHALL 只有一份共享实现：同步入口（`AbilitySlotHelper.AttachAbilityToSlot` / `RemoveAbilityFromSlot`）与请求工作流（`AbilityAttachRequest` / `AbilityRemoveRequest`）MUST 调用同一实现，MUST NOT 各自复制组件写入逻辑。装配成功时 SHALL 恰好触发一次 `AbilityBehaviorTrigger.OnGranted`；移除成功时 SHALL 恰好触发一次 `AbilityBehaviorTrigger.OnRemoved`。挂载校验失败（单位无 `AbilitySlotContainer`、技能实体无效、槽位越界、槽位被占、技能已归属其他单位）时 MUST NOT 写任何组件；同步入口 SHALL 抛 `InvalidOperationException`，请求工作流 SHALL 忽略失败并删除请求，MUST NOT 中断同批其余请求。

#### Scenario: 同步入口触发 OnGranted
- **WHEN** 技能带 `OnGranted` 行为并调用 `AbilitySlotHelper.AttachAbilityToSlot`
- **THEN** 技能进入槽位，且 `OnGranted` 效果实体被创建一次

#### Scenario: 同步入口触发 OnRemoved
- **WHEN** 已装配技能带 `OnRemoved` 行为并调用 `AbilitySlotHelper.RemoveAbilityFromSlot`
- **THEN** 技能解除归属，且 `OnRemoved` 效果实体被创建一次

#### Scenario: 请求工作流与同步入口等价
- **WHEN** 通过 `AbilityAttachRequest` 装配带 `OnGranted` 行为的技能
- **THEN** 技能进入槽位、`OnGranted` 触发一次、请求实体被删除，行为与同步入口相同

### Requirement: 打断标签只作用于正在施法的单位

`CastInterruptedTag` SHALL 只作为施法中的一次性打断意图使用。`TriggerActions.InterruptCast` SHALL 仅对拥有 `CastState` 的目标挂该标签；目标没有施法状态时 MUST NOT 挂标签。有效的新 `CastRequest` 开始时，系统 SHALL 清除残留的 `CastInterruptedTag`，使空闲期遗留标签不会立即打断新施法。

#### Scenario: 空闲目标执行打断动作

- **WHEN** `InterruptCast` 动作作用于没有 `CastState` 的单位
- **THEN** 不产生 `CastInterruptedTag`

#### Scenario: 施法中的目标执行打断动作

- **WHEN** `InterruptCast` 动作作用于拥有 `CastState` 的单位
- **THEN** 单位获得 `CastInterruptedTag`，由施法系统收尾

#### Scenario: 空闲期残留标签

- **WHEN** 空闲单位身上残留 `CastInterruptedTag`，随后收到有效 `CastRequest`
- **THEN** 系统清除该标签并正常开始新施法，不立即打断

### Requirement: 施法请求校验技能归属

`CastRequestSystem` SHALL 在处理非物品施法请求时校验技能归属：技能登记了 `AbilityOwner` 时，只有 `owner` 等于施法者的请求可以通过；技能没有 `AbilityOwner` 时 MUST 视为共享技能并保持可施放。归属校验失败的请求 MUST 被移除，且 MUST NOT 改变技能状态、消耗资源或启动施法。

#### Scenario: 非 owner 发起施法

- **WHEN** 单位 A 对单位 B 拥有的技能写入 `CastRequest`
- **THEN** 请求被移除，技能保持 `Ready`，A 不进入施法状态

#### Scenario: owner 发起施法

- **WHEN** 技能 owner 对自身技能写入 `CastRequest`
- **THEN** 请求通过校验并正常进入施法流程

#### Scenario: 无 owner 的共享技能

- **WHEN** 技能没有 `AbilityOwner`
- **THEN** 任意单位仍可按原规则发起施法

### Requirement: 走位施法覆盖待决移动任务时取消旧任务

当单位存在待决的 `MoveToTask`（`MoveContinuation.kind == ExecuteTask`）且超距 `CastRequest` 启动走位施法时，系统 SHALL 在写入本次施法的 `MoveCommand` 与 `MoveContinuation(CastAbility)` 前把旧任务标记为 `MoveTaskState { completed = false, cancelled = true }`，并 SHALL 保留本次施法状态与新移动命令。被覆盖的旧任务 MUST NOT 永久等待。

#### Scenario: 待决任务遇到超距施法
- **WHEN** 单位已通过 `UnitHelper.MoveToTask` 开始移动任务，随后收到超出施法距离的 `CastRequest`
- **THEN** `MoveTaskState.cancelled` 为 true 且 `completed` 为 false
- **AND** 单位仍有对应新施法的 `CastState`、`MoveCommand` 与 `MoveContinuation(CastAbility)`
- **AND** 新施法不继承旧任务的 `MoveContinuation`

### Requirement: 原生移动命令被外部覆盖后结束 ECS 移动

单位已有 `MoveCommand` 并向原生下发移动命令后，若 `UnitNativeSystem` 同步的原生订单快照显示当前订单不再是 move（`orderSynced=true` 且 `isMoveOrder=false`）且单位尚未到达目标，`MoveSystem` SHALL 结束该 ECS 移动：移除 `MoveCommand`、`MovingTag`、`MoveExecutionState`，并写入 `MoveOutcome`（`Overridden`，携带原 commandToken）。原生订单仍为 move 时 MUST 保持移动状态。

#### Scenario: 玩家手动命令覆盖

- **WHEN** ECS 移动已下发原生命令，随后原生当前订单变为空闲或其他订单
- **THEN** `MoveSystem` 写入 `MoveOutcome{Outcome=Overridden}` 并清理移动组件与标签

#### Scenario: 原生移动持续

- **WHEN** 原生当前订单仍为 move
- **THEN** ECS 移动命令与 `MovingTag` 保持，不产生 false Overridden
