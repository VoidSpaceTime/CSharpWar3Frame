## MODIFIED Requirements

### Requirement: 0 句柄不登记、不写回
`HandleHelper.HandleAdd/HandleRemove` SHALL 忽略 null 与 0 句柄；`NativeEntityIndex` MUST NOT 登记或反查 null/0 句柄。`UnitCreateNativeSystem` 与 `EffectNativeSystem` 在创建返回 0 时 MUST NOT 写回原生组件并 SHALL 移除请求/回收实体。其他创建路径（UI 输入、玩家事件桥、同步初始化、预置实体枚举、原生计时器）SHALL 对 0 句柄跳过后续原生调用或降级并输出诊断；计时器 0 句柄 MUST 销毁本次已创建句柄并抛 `InvalidOperationException`。

#### Scenario: 零句柄登记
- **WHEN** 以 null 或 0 句柄调用 `HandleAdd` / `NativeEntityIndex.Register`
- **THEN** 不抛异常、不写入索引，`TryGetByNative` 返回 false

#### Scenario: 单位创建失败
- **WHEN** `CreateUnit` 返回 0
- **THEN** 实体不获得 `UnitNative`，后续系统不会用 0 句柄驱动原生

#### Scenario: 特效创建失败
- **WHEN** 原生特效句柄为 0
- **THEN** 不写 `EffectNative`，视觉实体被回收

#### Scenario: 触发器创建失败
- **WHEN** `CreateTrigger` 返回 0（UI 输入、玩家事件桥或同步初始化）
- **THEN** 不调用该触发器的后续原生注册 API，输出诊断，其余初始化流程继续；同步仅保留本地处理器

#### Scenario: 组与区域创建失败
- **WHEN** `CreateGroup` 或 `GetWorldBounds` 返回 0
- **THEN** 跳过依赖该句柄的枚举与销毁调用，不抛异常

#### Scenario: 计时器创建失败
- **WHEN** `CreateTimer` 返回 0
- **THEN** 销毁本次已创建的非 0 计时器并抛 `InvalidOperationException`
