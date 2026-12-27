## ADDED Requirements

### Requirement: 范围查询施法者排除规则一致

`GroupHelper` 的圆形、矩形、线形、扇形与最近目标查询 SHALL 在所有参数组合下使用同一施法者规则：目标等于施法者时，仅当预设筛选包含 `TargetFilter.Self` 才保留，否则 MUST 排除。无筛选、自定义筛选、`maxTargets` 与默认快速路径 MUST NOT 改变该规则。

#### Scenario: 默认查询排除施法者

- **WHEN** 以默认 `TargetFilter.None` 查询并调用者位于查询范围内
- **THEN** 结果不包含施法者本人，只包含范围内其他目标

#### Scenario: 自定义筛选不改变施法者规则

- **WHEN** 传入恒通过的自定义筛选器但未指定 `TargetFilter.Self`
- **THEN** 结果与默认查询相同，同样不包含施法者本人

#### Scenario: 显式 Self 命中施法者

- **WHEN** 查询使用包含 `TargetFilter.Self` 的筛选
- **THEN** 施法者本人在范围内时被保留
