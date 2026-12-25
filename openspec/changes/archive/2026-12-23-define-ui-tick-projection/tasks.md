# Tasks

## 1. Spec 方案确认

- [x] 1.1 审核 `ui-control` spec delta 的主 tick 投影与子控件父节点契约。
- [x] 1.2 确认活动 `UIContext` 登记与 `UIInput.ProjectAll` 的执行时机。

## 2. 实施（待 spec 批准后）

- [x] 2.1 `UIContext`/`UIKit` 登记活动上下文；`UIInput` 增加主 tick 投影入口。
- [x] 2.2 `War3Init` 主 tick 接入投影。
- [x] 2.3 复合控件子 Frame 改用父控件 `Handle` 作为原生父节点。
- [x] 2.4 增加无输入投影、无变化零调用、子 Frame 原生父节点回归。

## 3. 验证与归档

- [x] 3.1 Release 重建、全量 SDK 回归、`openspec validate --all --strict` 通过。
- [x] 3.2 写 `summary.md` 并归档。
