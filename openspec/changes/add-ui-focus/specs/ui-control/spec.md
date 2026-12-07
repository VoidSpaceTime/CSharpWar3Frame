## ADDED Requirements

### Requirement: 鼠标焦点按上下文管理
`UIContext` SHALL 维护当前焦点控件，并支持切换焦点：获得焦点的控件 `Focused=true`，失去焦点的控件 `Focused=false` 并触发 `FocusChanged`。销毁持有焦点的控件 MUST 清空该上下文焦点。`UIInput.PollFocus` SHALL 在原生环境用 `DzGetMouseFocus` 的句柄在命中表中查找控件并切换焦点；非原生环境为空操作。

#### Scenario: 上下文内切换焦点
- **WHEN** 依次把焦点给同一上下文里的两个控件
- **THEN** 前者失焦、后者获焦，事件按变化次数触发

#### Scenario: 销毁焦点控件
- **WHEN** 持有焦点的控件被销毁
- **THEN** 该上下文焦点为空

#### Scenario: 默认门面
- **WHEN** 使用默认上下文
- **THEN** 其它上下文的焦点状态不受影响
