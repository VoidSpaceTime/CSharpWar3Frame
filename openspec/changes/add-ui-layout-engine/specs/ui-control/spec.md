## ADDED Requirements

### Requirement: 容器按测量与排布两阶段决定子控件矩形
容器 SHALL 实现 `ILayout`：`Measure()` 返回子节点所需最小尺寸，`Arrange()` 按当前锚点矩形排布。`UIComponent` SHALL 提供 `MinSize`、`ExpandWidth`、`ExpandHeight`；布局测量 SHALL 使用当前尺寸与最小尺寸中的较大值。`UIBoxContainer` SHALL 先满足全部子节点的最小主轴尺寸与间距，再把剩余主轴空间均分给声明扩展的子控件；交叉轴 SHALL 填满容器。`CenterContainer` 与 `MarginContainer` SHALL 提供对应的测量与排布。

#### Scenario: 固定项与扩展项
- **WHEN** 竖排容器包含一个固定最小高度子项和一个 `ExpandHeight` 子项
- **THEN** 固定项保持最小高度，扩展项获得剩余高度，二者宽度都等于容器宽度

#### Scenario: 重复刷新稳定
- **WHEN** 同一容器连续刷新两次且无输入变化
- **THEN** 子控件矩形保持不变
