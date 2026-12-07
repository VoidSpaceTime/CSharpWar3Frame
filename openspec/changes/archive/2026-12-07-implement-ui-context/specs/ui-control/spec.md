## ADDED Requirements

### Requirement: 命中与根容器按 UIContext 隔离
命中表与根容器 SHALL 归属 `UIContext`：控件通过 `AddChild` 从父节点继承上下文，切换上下文时 MUST 从旧命中集移除。`UIHitRegistry` SHALL 作为默认上下文的静态门面，行为与重构前一致。`UIKit` SHALL 支持指定上下文；`Build` SHALL 把根容器写入该上下文，且只有默认上下文才更新 `UIInput.Root`。同一进程存在多个上下文时，命中集合与命中结果 MUST NOT 互相影响。

#### Scenario: 两套 UI 并存
- **WHEN** 两个 `UIKit` 分别使用不同 `UIContext` 构建并显示面板
- **THEN** 各自命中表只包含自身控件，默认上下文保持为空

#### Scenario: 命中按控件所属上下文解析
- **WHEN** 用上下文 A 的根容器做命中查询
- **THEN** 只在上下文 A 的命中表中选胜者，不读取其它上下文

#### Scenario: 默认门面兼容
- **WHEN** 现有代码继续通过 `UIHitRegistry` 静态 API 操作
- **THEN** 行为与重构前一致
