## ADDED Requirements

### Requirement: 特效原生句柄先写回 ECS 再同步
`EffectNativeSystem` SHALL 在查询循环之外创建原生特效句柄，并在创建成功后立即把 `EffectNative` 写回 ECS，再执行位置、外观、动画与销毁同步。创建失败（0 句柄）MUST NOT 写 `EffectNative`，并 SHALL 回收该视觉实体。MUST NOT 采用"循环内创建、循环外统一写回"的顺序，避免同步阶段异常导致句柄丢失。

#### Scenario: 同步阶段异常
- **WHEN** 某特效创建句柄后，同轮后续原生同步调用抛异常
- **THEN** 已创建句柄仍保存在 ECS 中，不丢失、不重复创建

#### Scenario: 创建失败
- **WHEN** 原生特效创建返回 0
- **THEN** 不写 `EffectNative`，视觉实体被回收
