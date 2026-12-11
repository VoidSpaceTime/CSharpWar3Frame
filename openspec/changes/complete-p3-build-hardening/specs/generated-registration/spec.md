## ADDED Requirements

### Requirement: 注册生成器使用增量记录管线

系统、模板与 Schema 生成器 SHALL 在语法转换阶段计算注册所需的类型名、Kind/Order、诊断与可见性，输出可比较的记录；MUST NOT 把完整 `Compilation` 作为 `RegisterSourceOutput` 的输入。生成器 MAY 使用只输出 `bool` 的 provider 判断当前是否框架自身编译。诊断 ID、注册顺序、注册内容与 marker 类型 MUST 与改造前一致。

#### Scenario: 无关文件编辑

- **WHEN** 只修改一个未声明系统或模板的文件
- **THEN** 注册输出不会因整份 `Compilation` 变化而整体失效

#### Scenario: 输出保持一致

- **WHEN** 同一份源码分别用旧/新管线生成
- **THEN** 注册内容、诊断与 marker 完全一致
