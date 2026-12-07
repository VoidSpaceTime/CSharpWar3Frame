# 任务：implement-ui-context

## 0. 提案

- [x] 0.1 设计提案已归档，开始 A1 核心

## 1. 实施

- [x] 1.1 `UIContext`（命中表 + 根容器 + 观测）
- [x] 1.2 `UIComponent.Context` 与 `AddChild` 递归继承
- [x] 1.3 `SyncInteractive` / `Destroy` / `UILayout` 改走上下文
- [x] 1.4 `UIHitRegistry` 保留默认上下文门面
- [x] 1.5 `UIKit` 支持指定上下文；`Build` 写入根容器
- [x] 1.6 回归 `UI-context-isolation`

## 2. 后续（A1 剩余）

- [ ] 2.1 per-context 输入路由（capture/hover 派发）
- [ ] 2.2 per-context 布局引擎与 Theme 挂载

## 3. 验证

- [x] 3.1 `correctness` 58/58
- [x] 3.2 Debug/Release 全量 161/161
- [x] 3.3 `openspec validate implement-ui-context --strict`
