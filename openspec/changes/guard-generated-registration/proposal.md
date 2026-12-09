# 提案：生成注册的编译期护栏

- 状态：已实施并通过构建/回归
- 等级：`fast`；复盘：`R0 Direct`
- 来源：backlog P3（注册生成器静默失败）

## Why

系统、Schema 和模板注册都使用 `static partial void RegisterGenerated...()`。C# 允许 partial 方法没有实现，因此生成器未运行、崩溃或被移除时，编译仍然成功，只是注册表为空；问题被推迟到运行时（缺系统、AOT 缺 schema、模板不存在），且没有编译期提示。

## What Changes

- 三个生成器在产出注册代码的同时各生成一个标记类型：
  - `War3Frame.GeneratedSystemRegistrationMarker`
  - `War3Frame.GeneratedSchemaRegistrationMarker`
  - `War3Frame.TemplateInit.GeneratedTemplateRegistrationMarker`
- 运行时在 `Game.ECSInit` 与 `UnitTemplate.Initialize` 中引用这些类型。生成器缺失时类型不存在，构建直接失败，而不是静默空注册。
- 保留既有 `static partial void` 注册入口与生成内容，不改变注册顺序或调用时机。

## Non-Goals

- 不改变 `INamedTypeSymbol + CompilationProvider` 的增量缓存形态；该性能项单独处理。
- 不改变生成器的诊断 ID、排序或产物内容。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame.Generator/` | 三个生成器各增加一个标记类型输出 |
| `War3Frame/` | `ECSInit`、`UnitTemplate.Initialize` 增加编译期引用 |
| `Projects/Regression/` | `generator` 组应保持 10/10 |
| `FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |

## Capabilities

- Modified Capabilities：`generated-registration` 增加生成缺失时的编译期失败约束。

## 验收标准

1. 三个生成器产物均包含对应标记类型。
2. 移除任一生成器时，`War3Frame` 编译失败（类型不存在），而不是静默通过。
3. `generator` 组 10/10；Debug/Release 全量 188/188。
4. `openspec validate guard-generated-registration --strict` 通过。

## 风险与回滚

- 若构建环境故意不引用某个生成器（例如只做静态分析），现在会编译失败；这是期望行为，可按需禁用对应运行时引用。
- 回滚删除标记输出与引用即可恢复静默行为。
