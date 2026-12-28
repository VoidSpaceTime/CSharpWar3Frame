# 提案：客户端核心玩法垂直切片回归（自动执行）

## 元信息

- **Change ID**：`add-gameplay-vertical-slice`
- **提案等级**：`fast`（仅 `Projects/test` 客户端验证场景，无框架行为变更）
- **状态**：已实施并通过 JIT/AOT 客户端验证，待用户审核归档
- **创建**：2026-12-28
- **来源**：`production-readiness` P3.3

## Why

现有 `Projects/test` 场景大多是同步 ECS 内联验证；缺少一条在真实客户端 `Game.Store + Game.Root` 主循环和真实原生单位上自动跑完的核心玩法垂直切片：
模板单位创建 → 移动 → 施法/引导 → 伤害/Buff → 死亡/复活/入池 → 物品装备/使用 → UI 点击与键盘事件。

## What Changes

新增 `Projects/test/Scripts/Process/GameplayVerticalSliceScenario.cs`，通过 `Game.Tick` 状态机自动执行并输出 `SLICE PASS/FAIL`：

1. Setup/Native：注册 `slice_unit` 单位模板（生命 600/法力 300/攻击 20/4 物品槽/4 技能槽），为玩家 0/1 创建英雄与敌方目标；设置玩家关系为敌对；等待 `UnitNative` 句柄与属性就绪。
2. Move：`UnitHelper.MoveToTask` 让英雄移动，确认 ECS `Position` 随原生移动变化。
3. Cast：构建点目标引导技能（castPoint 0.05 / channel 0.2 / 范围伤害 50）并挂到英雄技能槽，发送 `CastRequest`，验证目标生命下降且施法/引导状态结束。
4. Buff：`BuffHelper.AddTimedBuff` 施加临时攻击加成，验证属性生效并按持续时间过期恢复。
5. Death/Reborn：设置 `rebornTime` 后 `KillUnit`，缩短计时验证进入 Corpse/ClearCorpse/RebornPending 后回到 Alive 且生命回满。
6. Pool：`RequestPool` 入池并验证计时 Buff 清理，`AcquirePooled` 回到 Alive。
7. Item：创建可消耗治疗物品并 `EquipToUnit` 到物品槽，降血后 `RequestUse`，验证治疗生效且消耗品被请求销毁。
8. UI：创建 `UIButton` 根控件，向 `UIInputQueue` 注入点击与 `UIKey.Z` 按下事件，验证 `Pressed` 与 `UIInput.KeyDown` 派发。

`Projects/test/Program.cs` 在 `War3Init` 后调用 `GameplayVerticalSliceScenario.Register()`。

## Non-Goals

- 不修改 `War3Frame/` 运行时行为；若切片发现缺陷，另行提案修复。
- 不替代 SDK 回归或双客户端联机探针；本场景只跑单客户端自动垂直切片。
- 不改其余场景的验证逻辑。

## Impact

| 区域 | 影响 |
|---|---|
| `Projects/test/` | 新增垂直切片场景并接入 `Program.cs` |
| `War3Frame/`、`FrameBuild/`、`CSharpWar3Frame/`、`Projects/Regression/` | 不受影响 |
| `Vendor/`、模型/资源 | 不受影响 |

## 验收标准

1. `Projects/test` 构建通过；SDK 回归不下降（基线 260/260）。
2. KKWE 客户端 `run test -b`（JIT）与 `run test -r`（AOT）日志出现完整 `SLICE PASS ...` 且最终 `SLICE DONE PASS`。
3. `openspec validate add-gameplay-vertical-slice --strict` 通过。

## 风险与回滚

- 场景依赖真实原生单位、移动、施法时机，使用 6 秒阶段超时；超时/失败输出原因但不中断客户端其它场景。
- 手动创建的 `slice_unit` 模板名可能与后续项目模板冲突（当前测试项目未使用）。
- 回滚：删除场景文件与 `Program.cs` 的 `Register()` 调用。
