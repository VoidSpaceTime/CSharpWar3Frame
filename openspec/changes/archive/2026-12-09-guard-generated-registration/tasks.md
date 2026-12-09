# 任务：guard-generated-registration

## 0. 提案

- [x] 0.1 确认 partial 方法无实现时编译不报错

## 1. 实施

- [x] 1.1 系统生成器输出 `GeneratedSystemRegistrationMarker`
- [x] 1.2 Schema 生成器输出 `GeneratedSchemaRegistrationMarker`
- [x] 1.3 模板生成器输出 `GeneratedTemplateRegistrationMarker`
- [x] 1.4 `ECSInit` / `UnitTemplate.Initialize` 引用标记类型

## 2. 验证

- [x] 2.1 生成产物包含三个标记类型
- [x] 2.2 `generator` 组 10/10
- [x] 2.3 Debug/Release 全量 188/188
- [x] 2.4 `openspec validate guard-generated-registration --strict`
