## ADDED Requirements

### Requirement: 输入派发状态按 UIContext 隔离
捕获、悬停与双击候选状态 SHALL 归属 `UIContext`。`UIInput.DispatchTo(root, input, time)` SHALL 以根容器所属上下文读写这些状态并派发事件；`CapturePointer` SHALL 写入控件所属上下文；控件销毁清理 MUST 只影响它所属的上下文。`UIInput.Capture` 与 `Pump` SHALL 继续以默认上下文为门面，行为与重构前一致。

#### Scenario: 两个上下文各自捕获
- **WHEN** 分别向两个上下文派发按下事件
- **THEN** 各自捕获自己的命中控件，互不覆盖

#### Scenario: 销毁只清所属上下文
- **WHEN** 上下文中正在捕获的控件被销毁
- **THEN** 只有该上下文的捕获被清空，其它上下文保持原状

#### Scenario: 默认门面兼容
- **WHEN** 现有代码使用 `UIInput.Capture` / `Pump`
- **THEN** 行为与重构前一致
