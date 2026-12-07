## ADDED Requirements

### Requirement: 布局只处理脏节点
布局刷新 SHALL 消费上下文维护的脏节点队列，MUST NOT 从根遍历整棵树来发现脏节点。几何变化 SHALL 把控件及其 LowNodes 依赖闭包入队；新增子树与窗口 resize SHALL 把整棵子树入队。队列 SHALL 去重，并在一次解析后清空。解析顺序 SHALL 保证父节点先于子节点。

#### Scenario: 单节点变更
- **WHEN** 只修改一个控件的 `Position` 或 `Size`
- **THEN** 下次刷新只处理该控件（及其依赖），诊断处理的节点数为 1

#### Scenario: 新增子树
- **WHEN** 通过 `AddChild` 加入一个带子节点的子树
- **THEN** 整棵子树进入队列并在下一次刷新解析

#### Scenario: 窗口 resize
- **WHEN** 消费到 resize 事件
- **THEN** 整棵树入队一次并解析
