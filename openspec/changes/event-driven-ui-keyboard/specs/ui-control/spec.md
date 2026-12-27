## MODIFIED Requirements

### Requirement: 按键事件默认不注册

按键事件 SHALL 默认关闭，仅在 `UIInput.EnableKeyEvents` 显式为 `true` 时启用；关闭时 MUST NOT 调用按键相关原生函数。开启后 SHALL 在 JASS trigger action 执行上下文中用真实 trigger 的字符串函数名版 `DzTriggerRegisterKeyEvent(trigger, key, status, false, funcName)` 为 94 键注册按下（`status=1`）与松开（`status=0`）回调，MUST NOT 使用 `DzTriggerRegisterKeyEventByCode`。原生回调 SHALL 仅在窗口激活、聊天框未打开且触发键码有效时读取键码与玩家并写入输入队列。所需原生函数缺失时 MUST 跳过按键注册并输出诊断。

#### Scenario: 默认配置

- **WHEN** 项目未设置 `EnableKeyEvents`
- **THEN** 不注册按键事件，不调用任何按键相关原生函数，鼠标与滚轮输入不受影响

#### Scenario: 显式开启

- **WHEN** 项目在初始化前设置 `EnableKeyEvents = true` 且所需原生函数可用
- **THEN** 在 trigger action 内以字符串函数名版 `DzTriggerRegisterKeyEvent` 注册 94 键按下/松开回调，不使用 `DzTriggerRegisterKeyEventByCode`

#### Scenario: 窗口失焦或聊天框打开

- **WHEN** 窗口未激活或聊天框打开时发生按键或松开
- **THEN** 回调不入队按键事件，恢复后不补发按下/松开
