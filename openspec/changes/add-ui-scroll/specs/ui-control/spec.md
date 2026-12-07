## ADDED Requirements

### Requirement: 滚动容器按内容高度钳制偏移
`ScrollContainer` SHALL 按子节点最小高度纵向排布，并在内容高于容器时允许滚动。`Scroll` SHALL 钳制在 `[0, MaxScroll]`，写入后 SHALL 触发重新布局并更新子控件位置。滚轮事件 SHALL 按 `ScrollStep` 调整偏移。当前实现 MUST NOT 裁剪超出容器的内容，此限制 SHALL 在实现与文档中显式标明。

#### Scenario: 内容超出容器
- **WHEN** 子节点高度之和大于容器高度
- **THEN** `MaxScroll` 为两者之差，滚动后子控件位置按偏移上移

#### Scenario: 越界滚动
- **WHEN** 把 `Scroll` 设为超出 `MaxScroll` 的值
- **THEN** 偏移被钳制到 `MaxScroll`

#### Scenario: 不裁剪
- **WHEN** 子控件滚动到容器可视区之外
- **THEN** 控件仍然可见（当前实现不裁剪），由业务层决定是否接受该降级
