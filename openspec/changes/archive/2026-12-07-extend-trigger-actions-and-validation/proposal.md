# 提案：触发器动作库与注册校验（T2/T5）

- 状态：2026-12-06 已按既定顺序实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：触发器系统梳理 T2、T5

## Why

- 动作库只有伤害、治疗、Buff 三种；想让触发器驱动移动或施法，必须自己 `TriggerActionRegistry.Register`，没有标准入口，参数约定也没有文档化。
- 规则配置错误（未注册的 id、缺参数、负冷却、次数非正）在注册时静默通过，直到匹配时才发现"动作没生效"，排查成本高。

## What Changes

- 增加两个内置动作：
  - id 4 `Move`：对事件主体写 `MoveCommand`（`paramF[0..1]`=坐标，`paramF[2]`=到达半径）。
  - id 5 `Cast`：对事件发起者写 `CastRequest`（`paramE[0]`=技能、`paramE[1]`=目标单位可选、`paramF[0..1]`=目标坐标）。
- `TriggerActions` 工厂增加 `Move(...)` 与 `Cast(...)` 强类型入口。
- `TriggerHelper.Register` 增加注册时校验：
  - 策略：`Cooldown` 冷却不得为负、`Count` 次数必须为正；
  - 条件/动作 id 必须已注册；
  - 内置条件/动作的参数长度必须满足约定，违规抛 `ArgumentException` 且不创建规则实体。
- 自定义条件/动作（id ≥ 100）只校验是否已注册，参数由注册方负责。

## Non-Goals

- 不引入连锁护栏（T3，需跨 Request→Event 传递链深，另案）。
- 不改变现有动作（Damage/Heal/BuffApply）的行为与参数约定。
- 动作仍然只写 ECS 意图，禁止原生调用。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `TriggerActionRegistry` 增两个内置动作；`TriggerSpecBuilder.TriggerActions` 增强类型工厂；`TriggerHelper` 增校验 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 T2、T5 用例 |

## Capabilities

- Modified Capabilities：`trigger-engine` 增加内置动作库与注册校验。

## 验收标准

1. `correctness` 42/42；Debug/Release 全量 145/145。
2. `Move` 动作只在主体上写 `MoveCommand`；`Cast` 动作只在发起者上写 `CastRequest`。
3. 参数缺失的内置动作在注册时抛 `ArgumentException`，规则实体不创建。
4. `openspec validate extend-trigger-actions-and-validation --strict` 通过。

## 风险与回滚

- 校验会让此前"静默无效"的规则在注册时抛异常；仓库内规则（含验证场景）均已满足参数约定。
- 新增动作使用 `MoveReason.PlayerCommand` 与新的命令 token，不改 `MoveSystem` 语义。
