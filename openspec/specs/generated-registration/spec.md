# generated-registration Specification

## Purpose
定义框架与消费项目的编译期模板注册、合法确定的代码生成、诊断及 demo/test/脚手架启动契约。

## Requirements

### Requirement: 按程序集注册模板
生成器 SHALL 为消费者生成自身的显式注册入口，调用框架公共注册 API；不得用跨程序集 partial 扩展框架。

#### Scenario: 框架与项目分离
- **WHEN** 三类模板声明在引用框架的项目中
- **THEN** 项目注册入口调用后 Unit/Ability/Item 模板全部可查

#### Scenario: 零模板与重复调用
- **WHEN** 项目无模板或重复初始化
- **THEN** 入口仍能编译，成功初始化后不重复构造模板，失败不伪标成功

### Requirement: 生成代码合法且确定
生成器 SHALL 使用语义完整类型名、转义字符串 literal 和 Ordinal 排序，对不能支持的声明给定位诊断。标有 Unit/Ability/Item 模板属性的记录类 SHALL 与普通类一起被检查；合法的记录类 SHALL 注册，不合法的记录类 MUST NOT 被静默跳过。生成器 MUST NOT 输出不满足必填成员构造约束的注册调用。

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
- **WHEN** 框架内的记录类标有 `[SystemRegister]`，包括其声明基类是普通框架系统的情形
- **THEN** 在该声明位置报告系统诊断，不生成对该类型的注册

#### Scenario: 无参构造不能满足必填成员
- **WHEN** 类型存在自身或继承的 `required` 成员，实际用于注册的可访问无参构造未声明 `SetsRequiredMembers`
- **THEN** 在声明位置报告既有模板或系统诊断，不生成该注册；已满足语言构造契约的合法类型照常注册

### Requirement: 项目与脚手架启动
demo/test 及其复制出的新项目 SHALL 在使用模板之前调用本项目 registrar，并具有 Analyzer 引用。

#### Scenario: 重命名项目
- **WHEN** New 从 demo 创建不同名称项目
- **THEN** 无需按程序集名手改 registrar 调用即可编译和注册

### Requirement: 生成 AOT 组件类型注册清单

生成器 SHALL 为当前编译单元中实现 `IComponent`、`ITag`、`ILinkComponent`、`ILinkRelation`、`IScript` 的类型产出确定顺序的注册清单，且 SHALL NOT 依赖运行期反射枚举类型。生成器 SHALL 检查声明类型及其全部外层类型的泛型和 file-local 状态；不会生成有效注册的嵌套组件 MUST 在组件的源声明位置报告 `WFGEN005`，且 MUST NOT 输出非法注册代码。

#### Scenario: 泛型外层组件
- **WHEN** `Outer<T>.Health` 实现 `IComponent`
- **THEN** 生成器在 `Health` 声明位置报告 `WFGEN005`，指出泛型外层类型不受支持
- **AND** 不生成 `RegisterComponent<global::Outer<T>.Health>()`

#### Scenario: 普通嵌套组件
- **WHEN** 非泛型外层中的嵌套类型实现 `IComponent`
- **THEN** 生成器照常生成完全限定注册代码

#### Scenario: 框架程序集
- **WHEN** 编译 `War3Frame`
- **THEN** 生成 `Game.RegisterGeneratedSchema()`，清单按完全限定类型名的 Ordinal 序覆盖全部上述类型

#### Scenario: 消费者程序集
- **WHEN** 编译引用框架的项目并声明自定义组件类型
- **THEN** 生成 `War3Frame.Generated.ProjectSchemaRegistration.Register()`，调用后消费者类型可参与 AOT 类型索引

#### Scenario: 无法确定的声明
- **WHEN** 声明为泛型、`file` 局部或抽象类型
- **THEN** 生成器给出带定位的诊断，且不静默跳过

#### Scenario: 输出确定性
- **WHEN** 同一编译单元重复编译
- **THEN** 生成的注册顺序与内容完全一致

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

### Requirement: 注册生成器使用增量记录管线

系统、模板与 Schema 生成器 SHALL 在语法转换阶段计算注册所需的类型名、Kind/Order、诊断与可见性，输出可比较的记录；MUST NOT 把完整 `Compilation` 作为 `RegisterSourceOutput` 的输入。生成器 MAY 使用只输出 `bool` 的 provider 判断当前是否框架自身编译。诊断 ID、注册顺序、注册内容与 marker 类型 MUST 与改造前一致。

#### Scenario: 无关文件编辑

- **WHEN** 只修改一个未声明系统或模板的文件
- **THEN** 注册输出不会因整份 `Compilation` 变化而整体失效

#### Scenario: 输出保持一致

- **WHEN** 同一份源码分别用旧/新管线生成
- **THEN** 注册内容、诊断与 marker 完全一致

### Requirement: Immediate 系统不得声明计时接口

`SystemKind.Immediate` 系统 SHALL NOT 实现 `ITimedSystem`。SystemGenerator SHALL 对此类框架系统在声明位置报错 `WFGEN003`，且 MUST NOT 为其生成注册调用。需要独立计时节拍的框架系统 SHALL 注册为 `SystemKind.Interval`，由 `ITimedSystem.Interval` 或 `TimedSystemRoot` 显式间隔决定执行频率。

#### Scenario: Immediate 系统实现 ITimedSystem

- **WHEN** 框架内标注 `[SystemRegister(SystemKind.Immediate, ...)]` 的系统实现 `ITimedSystem`
- **THEN** 生成器在声明位置报 `WFGEN003` 错误且消息包含 `ITimedSystem`
- **AND** 生成的系统注册不包含该系统

#### Scenario: Interval 系统声明 Interval

- **WHEN** 框架系统注册为 `SystemKind.Interval` 并实现 `ITimedSystem` 返回正间隔
- **THEN** 生成器生成不带显式间隔的 `Root.Add(new X())`，由 `TimedSystemRoot` 读取 `Interval`

### Requirement: 事件监听系统注册诊断

`SystemGenerator` SHALL 对带 `[EventListenerSystem]` 的框架类型校验：必须同时带 `[SystemRegister(SystemKind.Interval, order)]`、`order < 132`、不实现 `ITimedSystem`；校验失败 MUST 在类型声明位置报错并跳过注册生成。`[EventListenerSystem]` 仅允许框架程序集内的 `BaseSystem` 子类使用。

#### Scenario: 缺少系统注册

- **WHEN** 类型标注 `[EventListenerSystem]` 但未标注 `[SystemRegister]`
- **THEN** 生成器在声明位置报错，且不生成注册

#### Scenario: 合法事件监听系统

- **WHEN** 类型同时标注 `[EventListenerSystem]` 与合法的 `[SystemRegister(SystemKind.Interval, 126)]`
- **THEN** 生成器正常输出 `Root.Add(new X())` 注册

### Requirement: 模板手动注册拒绝重复与非法名称

`UnitTemplate.Register`、`ItemTemplate.Register` 与 `AbilityTemplate.Register` SHALL 校验模板名非空白、模板实例非空；同一注册表中同名模板已存在时 MUST 抛 `InvalidOperationException` 并保留首次注册的模板，MUST NOT 静默覆盖。`AbilityTemplate.Register` 仍须拒绝框架保留的 inline item 前缀。

#### Scenario: 重复注册被拒绝

- **WHEN** 对同一模板注册表连续以相同名称调用 `Register`
- **THEN** 第二次抛出 `InvalidOperationException`
- **AND** 首次注册的模板保持不变

#### Scenario: 空白名称被拒绝

- **WHEN** 以空白名称调用 `Register`
- **THEN** 抛出 `ArgumentException`
