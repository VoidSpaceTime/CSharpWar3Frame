## ADDED Requirements

### Requirement: 0 句柄不登记、不写回
`HandleHelper.HandleAdd/HandleRemove` SHALL 忽略 null 与 0 句柄。`NativeEntityIndex.Register/Unregister/TryGetByNative` MUST NOT 登记或反查 null/0 句柄。`UnitCreateNativeSystem` 在 `CreateUnit` 返回 0 时 MUST NOT 写 `UnitNative`、MUST NOT 登记反查索引，并 SHALL 移除创建请求。`EffectNativeSystem` 在原生特效创建返回 0 时 MUST NOT 写 `EffectNative`，并 SHALL 回收该视觉实体。

#### Scenario: 零句柄登记
- **WHEN** 以 null 或 0 句柄调用 `HandleAdd` / `NativeEntityIndex.Register`
- **THEN** 不抛异常、不写入索引，`TryGetByNative` 返回 false

#### Scenario: 单位创建失败
- **WHEN** `CreateUnit` 返回 0
- **THEN** 实体不获得 `UnitNative`，后续系统不会用 0 句柄驱动原生

#### Scenario: 特效创建失败
- **WHEN** 原生特效句柄为 0
- **THEN** 不写 `EffectNative`，视觉实体被回收
