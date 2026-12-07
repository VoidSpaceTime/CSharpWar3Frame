# 任务：fix-ui-layer-hosts

## 0. 提案

- [x] 0.1 确认多面板命中与动态面板失效
- [x] 0.2 用户确认按分层父容器实现

## 1. 回归先行（先红）

- [x] 1.1 新增 `UI-multi-panel-hit`、`UI-dynamic-panel-after-build`
- [x] 1.2 旧代码确认两处失败

## 2. 实施

- [x] 2.1 `UIRootFrame`（Ignore、全屏、不吞点击）
- [x] 2.2 `UIKit.Build` 建根容器 + 五个层容器
- [x] 2.3 面板/Tooltip 逻辑挂到层容器
- [x] 2.4 构建后 `Add` 立即初始化
- [x] 2.5 `Destroy` 清理层容器并复位 `UIInput.Root`

## 3. 验证

- [x] 3.1 `correctness` 57/57
- [x] 3.2 Debug/Release 全量 160/160
- [x] 3.3 `openspec validate fix-ui-layer-hosts --strict`
