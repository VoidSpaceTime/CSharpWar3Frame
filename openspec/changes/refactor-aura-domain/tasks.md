# 任务：refactor-aura-domain

## 0. 提案

- [x] 0.1 用户选择方案 B（统一 Aura 领域）
- [x] 0.2 确认分四阶段迁移

## 1. 基础设施（阶段 1）

- [x] 1.1 新增 `AuraAnchor` / `AuraShape` / `AuraFilter` / `AuraPayload` / `AuraPolicy` / `AuraMemberLink`
- [x] 1.2 新增 `AuraBinder.Update/Release`：成员差分、值/时长重算、离开清理
- [x] 1.3 `BuffHelper` 永久 Buff 支持 `RefreshDuration` 只更新值
- [x] 1.4 `correctness` 组新增 4 条 AURA 回归

## 2. 迁移地面区域（阶段 2）

- [x] 2.1 地面 Buff 直接使用 `AuraPayload`，删除 `GroundAreaBuffData` / `GroundAreaBuffLink`
- [x] 2.2 `GroundAreaCreateSystem` 为区域挂 `AuraShape` / `AuraFilter` / `AuraPayload` / `AuraPolicy`
- [x] 2.3 `GroundAreaBuffSystem` 改调 `AuraBinder`，按 `AuraPolicy` 节奏刷新
- [x] 2.4 区域结束（生命周期到期/反应转换）改为 `AuraBinder.Release`
- [x] 2.5 回归：`AURA-ground-area-uses-binder`（施加、离开删除永久 Buff、重进、区域释放）

## 3. 迁移单位光环（阶段 3）

- [x] 3.1 `AuraHelper.CreateAura` 附带发射器组件；Buff 实例按光环实体区分，多来源各自贡献
- [x] 3.2 `AuraSystem` 改调 `AuraBinder`，保持 0.1s 节奏、阵营过滤、死亡/孤儿处理
- [x] 3.3 `AuraHelper.RemoveAura/RemoveAllAuras` 走 `AuraBinder.Release`；删除 `AuraBuffLink`
- [x] 3.4 光环回归 `DomainRegression.Auras` 与 `C4-aura-skips-dead` 全过

## 4. 可选进出事件（阶段 4，延后另开）

- [ ] 4.1 成员差分时发 `AuraEnteredEvent` / `AuraExitedEvent`（等具体玩法需要时再开）

## 5. 验证

- [x] 5.1 Debug/Release 全量 150/150
- [x] 5.2 `openspec validate refactor-aura-domain --strict`
