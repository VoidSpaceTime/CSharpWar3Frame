# 任务：add-ui-layout-dirty

## 0. 提案

- [x] 0.1 A1 已归档，开始 A2 第一片

## 1. 实施

- [x] 1.1 `UIContext.LayoutDirty` 与诊断计数
- [x] 1.2 几何/结构变更统一标脏
- [x] 1.3 `ResolveDirty`/`FlushLayout` 脏门禁
- [x] 1.4 回归 `UI-layout-dirty-flush`

## 2. A2 后续

- [ ] 2.1 脏节点队列替换全树 Collect
- [ ] 2.2 `ILayout` + min size / size flags / expand
- [ ] 2.3 容器测量/排布重写

## 3. 验证

- [x] 3.1 `correctness` 60/60
- [x] 3.2 Debug/Release 全量 163/163
- [x] 3.3 `openspec validate add-ui-layout-dirty --strict`
