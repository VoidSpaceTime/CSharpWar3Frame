## ADDED Requirements

### Requirement: 原生调用拒绝 null 参数
`War3.CallNative` 与 `CallNative<T>` SHALL 在转换参数前检查 null；遇到 null 参数 MUST 抛出 `ArgumentException`（包含参数序号），MUST NOT 继续进入原生调用或抛出 `NullReferenceException`。合法参数（int/nint/float/bool/string/Action/DzAction）的转换与调用行为 MUST 保持不变。

#### Scenario: null 字符串参数
- **WHEN** 调用 `CallNative` 并传入 null 字符串
- **THEN** 抛出 `ArgumentException`，不执行原生函数

#### Scenario: 合法参数
- **WHEN** 传入非 null 的受支持类型
- **THEN** 行为与修改前一致
