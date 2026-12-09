## ADDED Requirements

### Requirement: 生成器缺失必须编译失败

系统、Schema 与模板生成器 SHALL 在产出注册代码的同时生成各自的标记类型：`GeneratedSystemRegistrationMarker`、`GeneratedSchemaRegistrationMarker`、`GeneratedTemplateRegistrationMarker`。运行时 SHALL 在 `Game.ECSInit` 与模板初始化路径引用这些标记类型；生成器未运行或被移除时，构建 MUST 因类型不存在而失败，MUST NOT 以空注册静默通过。

#### Scenario: 生成器正常运行

- **WHEN** 正常构建 `War3Frame`
- **THEN** 三个标记类型与既有注册代码一并生成，构建通过

#### Scenario: 生成器缺失

- **WHEN** 任一注册生成器未参与编译
- **THEN** 运行时引用的标记类型不存在，编译报错并指出缺失类型

#### Scenario: 注册内容不变

- **WHEN** 生成器正常产出
- **THEN** 系统、Schema 与模板的注册顺序和调用时机与引入护栏前一致
