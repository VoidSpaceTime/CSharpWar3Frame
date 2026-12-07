# 任务：add-ui-layout-queue

## 0. 提案

- [x] 0.1 A2 第一片（脏门禁）已归档
- [x] 0.2 用户确认实现脏节点队列

## 1. 实施

- [x] 1.1 `UIContext` 布局队列（去重）与两个入队入口
- [x] 1.2 `MarkDirty` / `AddChild` / `Destroy` / `Build` / `MarkResize` 改入队
- [x] 1.3 `ResolveDirty` 只消费队列，按父深度排序
- [x] 1.4 诊断计数 `LastLayoutResolveNodes`
- [x] 1.5 回归断言只处理变更节点

## 2. A2 后续

- [ ] 2.1 `ILayout` + min size / size flags / expand
- [ ] 2.2 容器测量/排布两阶段重写

## 3. 验证

- [x] 3.1 `correctness` 60/60
- [x] 3.2 Debug/Release 全量 163/163
- [x] 3.3 `openspec validate add-ui-layout-queue --strict`
