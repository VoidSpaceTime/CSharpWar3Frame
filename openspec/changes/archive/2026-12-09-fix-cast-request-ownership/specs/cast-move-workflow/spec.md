## ADDED Requirements

### Requirement: 施法请求校验技能归属

`CastRequestSystem` SHALL 在处理非物品施法请求时校验技能归属：技能登记了 `AbilityOwner` 时，只有 `owner` 等于施法者的请求可以通过；技能没有 `AbilityOwner` 时 MUST 视为共享技能并保持可施放。归属校验失败的请求 MUST 被移除，且 MUST NOT 改变技能状态、消耗资源或启动施法。

#### Scenario: 非 owner 发起施法

- **WHEN** 单位 A 对单位 B 拥有的技能写入 `CastRequest`
- **THEN** 请求被移除，技能保持 `Ready`，A 不进入施法状态

#### Scenario: owner 发起施法

- **WHEN** 技能 owner 对自身技能写入 `CastRequest`
- **THEN** 请求通过校验并正常进入施法流程

#### Scenario: 无 owner 的共享技能

- **WHEN** 技能没有 `AbilityOwner`
- **THEN** 任意单位仍可按原规则发起施法
