## ADDED Requirements

### Requirement: 无脏状态不重复解析与投影
`UIContext` SHALL 记录布局脏状态；控件几何变化、结构增删、可见性变化与窗口 resize SHALL 标记该状态。`FlushLayout` 在上下文不脏时 MUST 直接返回，MUST NOT 遍历控件树或执行原生投影。脏状态下 `FlushLayout` SHALL 解析一次并清除脏标记；同一轮内多次调用 MUST NOT 重复解析。

#### Scenario: 无变化的重复刷新
- **WHEN** 控件树无几何或结构变化，连续调用两次 `FlushLayout`
- **THEN** 第二次不执行解析，诊断计数不增加

#### Scenario: 几何变化
- **WHEN** 修改控件 `Position` 或 `Size` 后再刷新
- **THEN** 布局解析执行一次，计数增加 1

#### Scenario: 窗口 resize
- **WHEN** 消费到 resize 事件
- **THEN** 上下文被标记为脏，下一次刷新执行解析
