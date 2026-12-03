## ADDED Requirements

### Requirement: UI 原生事件按组独立探测
UI 输入 SHALL 对指针、移动、滚轮、窗口缩放与按键五组原生事件分别探测可用性；某组不可用时 MUST 只跳过该组并输出诊断，MUST NOT 因单组缺失放弃全部注册，也 MUST NOT 在未探测的情况下注册该组。

#### Scenario: 原版客户端
- **WHEN** 客户端未注入 DzAPI，所有事件函数地址为 0
- **THEN** 全部事件组跳过，`War3Init` 与主计时器照常启动

#### Scenario: 部分事件可用
- **WHEN** 指针、移动、滚轮、缩放可用而按键不可用
- **THEN** 前三组正常注册，按键组跳过并输出诊断

### Requirement: 按键事件默认不注册
按键事件 SHALL 默认关闭，仅在 `UIInput.EnableKeyEvents` 显式为 `true` 时注册；关闭时 MUST NOT 调用任何按键相关原生函数。

#### Scenario: 默认配置
- **WHEN** 项目未设置 `EnableKeyEvents`
- **THEN** 不注册按键事件，鼠标与滚轮输入不受影响

#### Scenario: 显式开启
- **WHEN** 项目设置 `EnableKeyEvents = true` 且按键函数可用
- **THEN** 按既有键位表注册按键事件
