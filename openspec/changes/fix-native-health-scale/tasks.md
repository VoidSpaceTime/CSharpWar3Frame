# 任务：fix-native-health-scale

## 0. 提案

- [x] 0.1 写 `proposal.md` / spec delta
- [x] 0.2 用户要求处理 backlog P1（D2）

## 1. 实施

- [x] 1.1 新增 `UnitNativeState`（FullScale / InitializeFull / NormalizeMax，零句柄保护）
- [x] 1.2 `UnitCreateNativeSystem` 创建后 `InitializeFull`
- [x] 1.3 `UnitNativeSystem` 首次见到单位时 `NormalizeMax` 并打 `UnitNativeScaleTag`
- [x] 1.4 `UnitRebornNativeSystem` 引用 `FullScale`

## 2. 验证

- [x] 2.1 `runtime` 41/41、`native-projection` 2/2、`build` 12/12、`correctness` 34/34
- [x] 2.2 客户端验证（2026-12-11）：框架创建 `hfoo` 后 `GetUnitState(MAX_LIFE/MAX_MANA)` 持续读到 `10000/10000`；日志 `%TEMP%\war3frame-client.log` 记录 `health-scale: entity=1 maxLife=10000 maxMana=10000`
- [x] 2.3 `openspec validate fix-native-health-scale --strict`；写 `summary.md`
