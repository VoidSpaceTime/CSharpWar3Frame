# Generated Registration Delta

## MODIFIED Requirements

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
