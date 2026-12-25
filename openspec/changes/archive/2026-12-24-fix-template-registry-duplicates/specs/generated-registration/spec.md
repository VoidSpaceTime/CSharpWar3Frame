## ADDED Requirements

### Requirement: 模板手动注册拒绝重复与非法名称

`UnitTemplate.Register`、`ItemTemplate.Register` 与 `AbilityTemplate.Register` SHALL 校验模板名非空白、模板实例非空；同一注册表中同名模板已存在时 MUST 抛 `InvalidOperationException` 并保留首次注册的模板，MUST NOT 静默覆盖。`AbilityTemplate.Register` 仍须拒绝框架保留的 inline item 前缀。

#### Scenario: 重复注册被拒绝

- **WHEN** 对同一模板注册表连续以相同名称调用 `Register`
- **THEN** 第二次抛出 `InvalidOperationException`
- **AND** 首次注册的模板保持不变

#### Scenario: 空白名称被拒绝

- **WHEN** 以空白名称调用 `Register`
- **THEN** 抛出 `ArgumentException`
