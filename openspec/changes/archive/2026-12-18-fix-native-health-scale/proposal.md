# 提案：原生生命/法力上限统一为 10000（fix-native-health-scale）

## 元信息

- **Change ID**：`fix-native-health-scale`
- **提案等级**：`light`
- **复盘强度**：`R0`
- **状态**：`已实施`
- **日期**：2026-12-06
- **目标一句话**：把原生生命/法力上限统一为 10000，使 `current/final × 10000` 的投影不再被单位自带上限截断。

## Why

backlog D2：属性投影按 `current/final × 10000` 写入 `SetUnitState(LIFE/MANA)`，但仓库从未设置原生上限。后果：

- 单位自带上限通常是几百（如步兵 420），写入的 0..10000 被截断到该上限，半血会显示为满血。
- 自动创建的资源若 `current` 仍为 0，首帧会写 `LIFE = 0`，单位直接表现为死亡。
- 复活系统 `UnitRebornNativeSystem` 已按 10000 满值写入，与其他路径口径不一致。

## What Changes

| 项 | 改动 |
|---|---|
| N1 | 新增 `UnitNativeState`（Native 层）：`FullScale = 10000`，零句柄直接返回 |
| N2 | 框架创建单位：`InitializeFull` 设置上限与当前值为 10000，随后由属性同步修正当前值 |
| N3 | 预置/其他既有单位：`UnitNativeSystem` 首次见到时 `NormalizeMax`，只改上限、保留比例，并打 `UnitNativeScaleTag` |
| N4 | `UnitRebornNativeSystem` 的 10000 常量改为引用 `UnitNativeState.FullScale` |

## Non-Goals

- 不改属性系统本身（`current` 初值仍由 `CreateAttr` 设为 baseValue）。
- 不改 UI 显示；框架 UI 读 ECS 属性，不读原生血量条。
- 不处理地图原生单位的独立血量条显示差异。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 受影响：新增 Native 辅助、`UnitCreateNativeSystem`、`UnitNativeSystem`、`UnitRebornNativeSystem`、新增 `UnitNativeScaleTag` |
| `War3Frame.Generator/` | 不受影响；新 Tag 会被 schema 生成器自动收录 |
| `FrameBuild/` | 不受影响 |
| `CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `runtime` / `native-projection` 回归需保持通过 |

## 验收标准

1. 创建与预置两条路径都不会把原生上限留为几百。
2. `runtime`、`native-projection`、`correctness` 组全绿。
3. 客户端验证（需批准）：创建单位后 `GetUnitState(MAX_LIFE) == 10000`，且生命条不是满格假象。

## 风险与回滚

- 原生上限改为 10000 后，`GetUnitState` 读到的血量是 0..10000 的归一化值；原生血量不用于显示，界面由框架读取 ECS 属性自绘。
- 外部脚本若直接读原生血量，需按归一化口径换算。
- 回滚：移除 `UnitNativeState` 调用与 Tag。

## 分级判定

- 影响范围：`War3Frame` Native 层与一个 Tag。
- 风险等级：中（原生状态口径变化）。
- 可逆性：高。
