# 提案：统一光环/地面区域为 Aura 领域（分阶段）

- 状态：已实施（阶段 1–3 完成并通过 SDK 验证）；阶段 4（进出事件）延后另开
- 等级：`architecture`；复盘：`R2 Targeted`
- 来源：效果管线梳理 E1，以及用户选择"统一成通用 Aura 域（方案 B）"

## Why

仓库里有两套"范围内持续施加"的实现：

| | `AuraSystem`（单位光环） | `GroundAreaBuffSystem`（地面区域） |
|---|---|---|
| 中心 | 跟随 owner | 固定坐标 |
| 成员 | `AuraBuffLink` | `GroundAreaBuffLink` |
| Buff | 永久、建时算值 | 永久、建时算值 |
| 离开 | 立即删 | 立即删 |
| 重叠 | 各光环实例独立（buffId 带 auraId） | 同 buffId 共用一个实例，链接被覆盖 |

由此产生 E1：两个同 buffId 地面区域重叠时，link 归属来回切换，先结束的区域不删 Buff、后结束的区域把 Buff 删掉，目标仍在另一区域内，造成一帧属性抖动；同时两者都不支持"施法者升级后数值跟随"和"离开后残留时长"。

## What Changes（分四阶段）

1. **基础设施（本次完成）**：新增 `AuraAnchor` / `AuraShape` / `AuraFilter` / `AuraPayload` / `AuraPolicy` / `AuraMemberLink` 与 `AuraBinder`；成员关系记在独立链实体上，支持一个单位同时属于多个发射器；刷新时重算数值与时长的公式；永久 Buff 的 `RefreshDuration` 支持只更新值。
2. **迁移地面区域**：`GroundAreaBuffSystem` 改调 Binder，`GroundAreaBuffData` 增加值/时长公式；删除 `GroundAreaBuffLink` 旧路径。
3. **迁移单位光环**：`AuraSystem` 改调 Binder，保持 0.1s 节奏与阵营过滤语义；`AuraHelper` 公开签名不变；旧链路标记待移除。
4. **（可选）进出事件**：成员差分时发 `AuraEnteredEvent` / `AuraExitedEvent`（带 `TriggerEventMarker`），供触发器使用。

## Non-Goals

- 不改 `GroupHelper` / 空间网格的过滤语义。
- 不在本阶段引入锥形/线形范围。
- 不删除 `AuraConfig` / `AuraEffect` / `AuraBuffLink` 等公开类型（阶段 3 再评估兼容映射）。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 新增 1 个组件文件、1 个 Binder；`BuffHelper` 增加永久 Buff 的只更新值分支 |
| `War3Frame.Generator/` | 不受影响（AOT schema 自动覆盖新组件） |
| `FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 4 条 AURA 回归 |

## Capabilities

- Added Capabilities：`aura-domain`（发射器模型、成员/Buff 生命周期、duration 语义）。

## 验收标准

1. `AURA-binder-adds-and-refreshes`：首次刷新建立成员并施加 Buff；再次刷新只更新数值，实例数不变。
2. `AURA-binder-removes-permanent-on-leave`、`AURA-binder-keeps-timed-on-leave`：永久/有时长两种离开语义正确。
3. `AURA-binder-keeps-covered-buff`：重叠发射器单方离开不删仍被覆盖的 Buff。
4. Debug/Release 全量回归全过；`openspec validate refactor-aura-domain --strict` 通过。

## 风险与回滚

- 阶段 1 为纯新增，不改现有系统调用，回滚只需删除新文件与 `BuffHelper` 的永久刷新分支。
- 阶段 2/3 会改变地面区域与单位光环的刷新频率与数值更新时机，需分别回归后再归档。
