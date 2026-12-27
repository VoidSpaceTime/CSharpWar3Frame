## MODIFIED Requirements

### Requirement: 按键事件默认不注册

按键事件 SHALL 默认关闭，仅在 `UIInput.EnableKeyEvents` 显式为 `true` 时启用；关闭时 MUST NOT 调用按键相关原生函数。开启后 SHALL 在 Async tick 通过 `DzIsKeyDown` 轮询 94 键并用状态边沿生成 `KeyDown`/`KeyUp` 原始输入，MUST NOT 调用按键事件注册原生 API 或创建按键 trigger。轮询依赖 `DzIsKeyDown`、`DzIsWindowActive` 与 `DzIsChatBoxOpen`；任一缺失时 MUST 跳过按键轮询并输出诊断。窗口未激活或聊天框打开时 MUST 跳过采样并清空按下状态，MUST NOT 补发事件。

#### Scenario: 默认配置

- **WHEN** 项目未设置 `EnableKeyEvents`
- **THEN** 不轮询按键，不调用任何按键相关原生函数，鼠标与滚轮输入不受影响

#### Scenario: 显式开启

- **WHEN** 项目在初始化前设置 `EnableKeyEvents = true` 且三个按键相关原生函数可用
- **THEN** 在每次 Async tick 通过 `DzIsKeyDown` 轮询键位并生成状态边沿事件，不调用 `DzTriggerRegisterKeyEventByCode`

#### Scenario: 窗口失焦或聊天框打开

- **WHEN** 窗口未激活或聊天框打开时发生按键或松开
- **THEN** 本轮不采样，按下状态被清空，恢复后不补发按键事件

## ADDED Requirements

### Requirement: 键盘事件派发与轮询

`UIInput.Pump` SHALL 处理 `UIRawKind.KeyDown` 与 `UIRawKind.KeyUp`：仅本地玩家输入通过，非本地玩家 MUST 被丢弃。无派发根或根已销毁时 MUST 按现有规则丢弃按键输入，不积压到新根。单个按键事件回调抛出异常时 MUST 捕获并记录，且 MUST NOT 中断同批后续输入。按键回调在 Async tick 执行，MUST NOT 直接修改同步 `Game.Store`，同步意图 SHALL 经 `UISyncBridge` 或 `AsyncHelper` 提交。`UIInput` SHALL 提供默认上下文的静态 `KeyDown`/`KeyUp` 门面，并 SHALL 提供 `IsKeyDown` 轮询：仅在原生 `DzIsKeyDown` 可用时调用原生函数，否则返回 `false` 而不触发原生调用。

#### Scenario: 本地按键派发

- **WHEN** 队列中有一条本地玩家的 `KeyDown`，其键码为 `UIKey.A`
- **THEN** 根上下文的 `KeyDown` 事件收到键码 `A`、原键码 65、该玩家索引与事件时间

#### Scenario: 非本地玩家输入

- **WHEN** 队列中的按键事件玩家索引不是本地玩家
- **THEN** 不派发任何按键事件

#### Scenario: 回调异常隔离

- **WHEN** 一个 `KeyDown` 处理器抛出异常，同一批还有后续按键或鼠标输入
- **THEN** 异常被捕获并记录，后续输入仍被处理

#### Scenario: 原生轮询不可用

- **WHEN** `DzIsKeyDown` 地址为 0 时调用 `UIInput.IsKeyDown`
- **THEN** 返回 `false` 且不抛出异常、不调用无效原生函数
