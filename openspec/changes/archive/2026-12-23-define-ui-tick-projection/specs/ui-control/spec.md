## ADDED Requirements

### Requirement: 主 tick 驱动 UI 脏投影

主 tick SHALL 在每个活动 `UIContext` 的根控件存在且原生就绪时调用一次根 `FlushLayout()`，即使本 tick 没有任何输入事件。`FlushLayout` 无脏变化时 MUST 直接返回，不得调用原生 setter；输入派发前仍 SHALL 先执行一次布局刷新以保证命中测试使用最新布局。

#### Scenario: 无输入属性变化

- **WHEN** 在没有鼠标/键盘输入的情况下修改控件 `Position`、`Size`、`Alpha` 或 `Text`
- **THEN** 下一 tick 原生投影恰好执行一次
- **AND** 后续无变化 tick 不调用任何原生 setter

#### Scenario: 输入前刷新

- **WHEN** 鼠标事件进入 `UIInput.Pump`
- **THEN** 派发命中测试前布局已刷新

### Requirement: 子控件原生父节点使用父控件 Handle

复合控件创建的子 Frame SHALL 以该复合控件自身的原生 `Handle` 作为原生父节点，MUST NOT 使用外层构造参数 `parent`；层宿主与根宿主仍 SHALL 挂到其上级原生节点。

#### Scenario: Tooltip 子文本父节点

- **WHEN** 创建 `UITooltip`
- **THEN** `Title` 与 `Description` 的原生父节点等于 Tooltip 的 `Handle`

#### Scenario: Button 与 Slot 图标父节点

- **WHEN** 创建 `UIButton` 或 `UISlot`
- **THEN** 子图标/计数文本的原生父节点等于所属复合控件的 `Handle`
