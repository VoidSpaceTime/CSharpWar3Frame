## ADDED Requirements

### Requirement: 命中只派发给非 Ignore 控件
`UILayout.Hit` 选择点击胜者时 SHALL 跳过 `MouseFilter.Ignore` 的控件；即使该控件仍在命中注册表中（`Interactive=true`），也 MUST NOT 成为胜者、MUST NOT 触发点击回调。`MouseFilter.Stop` 命中时 SHALL 吞掉世界点击；`Pass` 命中时 SHALL 派发但不单独吞世界点击。捕获中的控件优先于普通命中。

#### Scenario: Ignore 控件在指针下
- **WHEN** `Interactive=true` 但 `MouseFilter=Ignore` 的控件覆盖指针位置
- **THEN** 它不会成为命中胜者，点击派发给其它符合条件的控件或世界

#### Scenario: Stop 控件在指针下
- **WHEN** `MouseFilter=Stop` 的控件覆盖指针位置
- **THEN** 它成为胜者，且该次点击吞掉世界点击

### Requirement: 销毁控件清理指针状态
控件销毁时，输入系统 SHALL 清空仍指向它的捕获、悬停与双击候选引用，避免后续派发或公开查询读到已销毁对象。

#### Scenario: 拖拽中销毁
- **WHEN** 控件处于捕获状态时被销毁
- **THEN** `UIInput.Capture` 立即变为空
