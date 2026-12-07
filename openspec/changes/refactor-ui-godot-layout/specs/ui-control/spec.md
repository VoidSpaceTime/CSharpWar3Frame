## ADDED Requirements

### Requirement: UI 布局按 Godot 语义子集解耦
控件树 SHALL 与布局策略分离：控件描述结构、可见性与尺寸意图，`ILayout` 描述锚点或容器策略。布局 SHALL 支持最小尺寸、尺寸标志与剩余空间扩展；容器 SHALL 通过测量与排布两个阶段决定子控件矩形，MUST NOT 直接写绝对坐标。旧的 `Position/Size/SetPoint/ApplyPreset` SHALL 映射到锚点布局并保持现有行为。

#### Scenario: 锚点四角定位
- **WHEN** 控件设置四个锚点与偏移
- **THEN** 其矩形按父矩形计算，父尺寸变化后重新排布

#### Scenario: 容器按最小尺寸排列
- **WHEN** 子控件声明最小尺寸且部分声明扩展
- **THEN** 容器先满足最小尺寸，再把剩余空间分配给扩展项

#### Scenario: 旧接口兼容
- **WHEN** 现有代码继续使用 `Position/Size/ApplyPreset`
- **THEN** 行为与重构前一致

### Requirement: UI 结构状态收敛到可实例化上下文
命中表、输入路由、布局引擎与主题 SHALL 归属可实例化的 `UIContext`；同一进程存在多个上下文时 MUST NOT 互相干扰。静态 API SHALL 保留为默认上下文的门面，行为与重构前一致。

#### Scenario: 两套 UI 并存
- **WHEN** 同时创建两个 `UIContext`
- **THEN** 各自的命中与布局互不影响

### Requirement: 布局刷新只处理脏节点
控件几何或可见性变化 SHALL 向根冒泡标记；`FlushLayout` SHALL 只处理脏队列，无脏节点时为 O(1)，MUST NOT 每次输入遍历整棵树。原生投影 SHALL 只针对脏控件执行。

#### Scenario: 无变化的鼠标移动
- **WHEN** 控件树没有任何几何/可见性变化，仅发生指针移动
- **THEN** 布局刷新不遍历全树、不重复投影原生控件
