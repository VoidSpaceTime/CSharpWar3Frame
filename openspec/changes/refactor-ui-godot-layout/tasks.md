# 任务：refactor-ui-godot-layout

## 0. 提案

- [x] 0.1 用户确认 Godot 语义子集、允许原生探针、业务面板暂不做
- [ ] 0.2 用户审阅本提案与设计

## 1. 前置（已完成，独立变更）

- [x] 1.1 `fix-ui-layer-hosts`：固定层级宿主树 + 动态面板挂载

## 2. A1：UIContext 实例化

- [ ] 2.1 `UIContext`（宿主根/命中表/输入路由/布局/主题）
- [ ] 2.2 静态门面转调默认 context，公开 API 不变
- [ ] 2.3 多 context 隔离回归

## 3. A2：布局内核

- [ ] 3.1 `ILayout` + Anchor/Box/Center/Margin
- [ ] 3.2 min size / size flags / expand
- [ ] 3.3 脏节点上行 + 根级队列，替换全树 Collect
- [ ] 3.4 纯计算布局回归

## 4. B：Theme 与 adaptive

- [ ] 4.1 Theme（字体/颜色/纹理/边距 + overrides）
- [ ] 4.2 adaptive：`DzGetClientWidth/Height` + resize 重算
- [ ] 4.3 主题与缩放回归

## 5. C：Scroll 与 focus

- [ ] 5.1 裁剪探针（客户端验证）
- [ ] 5.2 `ScrollContainer`（裁剪不可用时降级）
- [ ] 5.3 鼠标 focus（`DzGetMouseFocus`）；键盘保持 opt-in

## 6. 验证

- [ ] 6.1 每阶段 Debug/Release 全量通过
- [ ] 6.2 `openspec validate refactor-ui-godot-layout --strict`
