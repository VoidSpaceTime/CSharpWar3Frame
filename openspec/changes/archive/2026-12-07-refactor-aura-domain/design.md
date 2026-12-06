# 设计：Aura 领域统一模型

## 组件与职责

| 组件 | 字段 | 职责 |
|---|---|---|
| `AuraAnchor` | `owner`, `followOwner` | 中心来源：跟随 owner 或使用发射器自身 `Position`（地面区域） |
| `AuraShape` | `radius` | 平面作用半径 |
| `AuraFilter` | `filter`, `customFilterId`, `useRelationFlags`, `affectSelf/Allies/Enemies` | 目标筛选：`TargetFilter` 路径（地面区域）或阵营开关路径（单位光环） |
| `AuraPayload` | `buffId`, `attrTypeId`, `modifyType`, `value`, `fallbackValue`, `duration`, `fallbackDuration`, `caster`, `ability` | 施加的 Buff 与公式来源 |
| `AuraPolicy` | `updateInterval`, `timeSinceUpdate` | 每个发射器自己的刷新节奏 |
| `AuraMemberLink` | `emitter`, `unit` | 成员关系；独立链实体，一个单位可属于多个发射器 |

## 刷新流程（`AuraBinder.Update`）

1. 读取 `AuraShape/AuraFilter/AuraPayload`，缺任一直接返回。
2. 计算中心（`AuraAnchor` + `Position`）；中心丢失时清理全部成员。
3. 取候选：`useRelationFlags=false` 走 `GroupHelper.FindInCircle`，`true` 走 `Position` 扫描 + 阵营过滤。候选必须带 `UnitLifeState`。
4. 读现有成员链（`emitter.GetIncomingLinks<AuraMemberLink>()`），建立 `unitId → (unit, link)`。
5. 对每个候选：不在成员集合则创建链实体；然后 `ApplyOrRefresh`（每次重算值与时长）。
6. 对不在候选中的成员：删链；`duration > 0` 保留 Buff 自然到期，否则在确认没有其他同 buffId 发射器覆盖后删除并打 `AttrDirty`。

## Buff 刷新语义

- 统一使用 `BuffRefreshBehavior.RefreshDuration`：
  - `duration > 0`：`RefreshCore` 重置剩余时间并更新值（值不同才打脏）；
  - `duration <= 0`：`HandleExistingBuff` 的永久分支新增 `RefreshDuration` 处理，只更新值。
- Buff 实例身份仍为 `(buffId, attrTypeId)`，同 buffId 不叠层。

## 排序与结构安全

- Binder 只被系统在查询循环外调用；内部对成员链/ Buff 的增删都在收集之后执行。
- 不依赖 `CommandBuffer`：`AuraSystem` 目前只借它取 store，实际结构变更一直是"先收集再应用"。Binder 沿用同样的显式收集方式，避免命令延迟带来的调试成本。

## 迁移阶段

1. 基础设施（已完成）：组件 + Binder + 回归，现有系统不改调用。
2. 地面区域：`GroundAreaBuffSystem` 调 Binder；`GroundAreaBuffData` 增加 `value`/`duration` 公式化字段；删除 `GroundAreaBuffLink`。
3. 单位光环：`AuraSystem` 调 Binder；`AuraConfig/AuraEffect` 映射到发射器组件；`AuraHelper` 签名不变。
4. 可选：成员差分事件。

## 已知约束

- 有时长 Buff 的 duration 必须大于发射器 `updateInterval`，否则区域内到期闪烁；阶段 2 在构建/注册时校验。
- 同 buffId 多发射器重叠时，每轮按查询顺序刷新，最后处理者决定数值（顺序确定，锁步一致）。
