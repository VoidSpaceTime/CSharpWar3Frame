# Tasks

## 1. 注册表校验

- [x] 1.1 Unit/Item/Ability 模板 `Register` 校验名称与模板非空。
- [x] 1.2 重复注册抛 `InvalidOperationException` 且不覆盖首次模板。

## 2. 回归与验证

- [x] 2.1 增加重复注册与空白名称回归。
- [x] 2.2 Release 重建、全量 SDK 回归、`openspec validate --strict`、写 summary 并归档。
