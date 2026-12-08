## ADDED Requirements

### Requirement: 单位终态收尾只在 Disposing 阶段执行
`UnitHelper.CleanupFinalizeEntityDispose` SHALL 只对 `UnitLifecyclePhase.Disposing` 的单位执行收尾；其它阶段（含 Alive/Death/Corpse/Pooled）MUST 抛出 `InvalidOperationException` 且 MUST NOT 删除实体或回收附属对象。收尾必须在原生移除（`UnitRemoveNativeSystem`）之后调用。

#### Scenario: 错误阶段调用
- **WHEN** 对 Alive 单位调用终态收尾
- **THEN** 抛异常，实体与附属对象保持不变

#### Scenario: Disposing 阶段
- **WHEN** 对 Disposing 单位调用终态收尾
- **THEN** 移除光环/物品/技能/属性并删除实体
