## ADDED Requirements

### Requirement: 原生生命法力上限与投影刻度一致
框架管理的单位 SHALL 把原生生命与法力上限统一为 10000，使 `current/final × 10000` 的属性投影不被单位自带上限截断。

#### Scenario: 框架创建单位
- **WHEN** `UnitCreateNativeSystem` 创建原生单位
- **THEN** 原生生命/法力上限与当前值均为 10000，随后由属性同步写回真实当前值

#### Scenario: 预置或其他既有单位
- **WHEN** `UnitNativeSystem` 首次遇到尚未归一化的 `UnitNative`
- **THEN** 只把上限设为 10000 并打 `UnitNativeScaleTag`，保留其原有生命/法力比例，且同一单位不再重复处理

#### Scenario: 零句柄
- **WHEN** 回归以零句柄驱动索引逻辑
- **THEN** 不做任何原生调用
