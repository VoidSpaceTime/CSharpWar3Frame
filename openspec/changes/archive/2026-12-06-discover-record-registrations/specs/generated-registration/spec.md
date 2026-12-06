## MODIFIED Requirements

### Requirement: 生成代码合法且确定
生成器 SHALL 使用语义完整类型名、转义字符串 literal 和 Ordinal 排序，对不能支持的声明给定位诊断。标有 Unit/Ability/Item 模板属性的记录类 SHALL 与普通类一起被检查；合法的记录类 SHALL 注册，不合法的记录类 MUST NOT 被静默跳过。

#### Scenario: 特殊名称和类型
- **WHEN** 模板名称包含引号/反斜杠/换行，或类型在全局/嵌套命名范围
- **THEN** 生成代码合法且注册键与原字符串一致

#### Scenario: 外部系统顺序
- **WHEN** 消费者声明当前不支持的跨程序集系统注册，包括标有 `[SystemRegister]` 的记录类
- **THEN** 明确报告输入不支持，不将系统追加到事件清理之后

#### Scenario: 记录类作为模板
- **WHEN** `record` 或 `record class` 声明有模板属性，并满足原有接口、构造和名称契约
- **THEN** registrar 像普通类一样注册该记录类；缺少合法无参构造等情况在声明位置报告模板诊断

#### Scenario: 不合法的框架记录系统
- **WHEN** 框架内的记录类标有 `[SystemRegister]` 但不满足既有系统约束
- **THEN** 在该声明位置报告系统诊断，不注册该类型
