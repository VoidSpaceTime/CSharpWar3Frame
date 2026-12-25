## MODIFIED Requirements

### Requirement: 控件 API 属性化

系统 SHALL 用属性表达控件状态：`Position`、`Size`、`Alpha` 与文本控件的 `Text`。位置与 `Size` SHALL 使用屏幕比例，SHALL NOT 使用像素语义。`ZIndex` SHALL 只读，由创建期层序决定。控件 SHALL 通过 `AddChild` 加入父节点，构造 SHALL NOT 隐式挂树。`Alpha` 与 `Text` 的属性写入 SHALL 只更新控件状态并把所属上下文标记为需要投影，MUST NOT 在 setter 内直接调用原生 Frame setter；实际原生写入 SHALL 由下一次布局/异步 tick 投影完成，并仅在值相较已投影状态发生变化时调用原生。

#### Scenario: 属性写入即生效

- **WHEN** 设置控件的 `Position` / `Size` / `Alpha` 或文本控件的 `Text`
- **THEN** 控件状态或锚点被标记并在下一次批算投影到 Frame，调用方无需手写坐标换算

#### Scenario: 属性写入延迟调用原生

- **WHEN** 只修改 `Alpha` 或文本控件 `Text` 并检查 setter 路径
- **THEN** setter 只更新控件状态并排队，不直接调用原生 Frame setter；实际写入由下一次投影完成

#### Scenario: ZIndex 只读

- **WHEN** 检查 UI 公共 API
- **THEN** 不存在可写 `ZIndex` 的成员，层序只能由创建序决定

### Requirement: 异步 tick 驱动 UI 脏投影

Async tick SHALL 在每个活动 `UIContext` 的根控件存在且原生就绪时调用一次根 `FlushLayout()`，使用本地 `AsyncTime`，即使本 tick 没有任何输入事件；同步主 tick MUST NOT 调用 UI 输入派发或 UI 投影。`FlushLayout` 无脏变化时 MUST 直接返回，不得调用原生 setter；输入派发前仍 SHALL 先执行一次布局刷新以保证命中测试使用最新布局。`Alpha` 与文本变化 SHALL 写入上下文脏状态，在下一次投影比较已投影状态后按需调用原生 setter；无变化时 MUST NOT 重复调用。

#### Scenario: 无输入属性变化

- **WHEN** 在没有鼠标/键盘输入的情况下修改控件 `Position`、`Size`、`Alpha` 或 `Text`
- **THEN** 下一 Async tick 原生投影恰好执行一次
- **AND** 后续无变化 Async tick 不调用任何原生 setter

#### Scenario: 主 tick 不碰 UI

- **WHEN** 同步主 tick 执行
- **THEN** 不调用 `UIInput.Pump` 或 `UIInput.ProjectAll`

#### Scenario: 输入前刷新

- **WHEN** 输入事件在 Async tick 交给 `UIInput.Pump`
- **THEN** 命中测试前先完成必要布局刷新

## ADDED Requirements

### Requirement: UI 输入批次异常隔离与事件时间

`UIInput.Pump` SHALL 在派发批次中的每条输入前重新确认派发根仍然存在且未销毁；根失效时 MUST 停止处理剩余批次而不抛异常。单条输入触发的事件回调抛出异常时 MUST 捕获并记录，不得穿透 Async tick，且 MUST 继续处理同批后续输入。松开路径无论 `Released` 或 `DragStop` 回调是否抛异常都 SHALL 清空指针捕获。每条原始输入 SHALL 记录事件发生的本地时间，双击判定 SHALL 按事件时间而非批处理时间计算，跨双击窗口的积压点击 MUST NOT 被误判为双击。

#### Scenario: 批次中销毁根本

- **WHEN** 某条输入的 `Pressed` 回调销毁当前派发根
- **THEN** 同批剩余输入不再访问已销毁根，`Pump` 不抛异常

#### Scenario: 回调抛出异常

- **WHEN** 某条输入的回调抛出异常，同批还有后续松开输入
- **THEN** 异常被记录，后续松开仍被派发，且捕获状态被清理

#### Scenario: 积压点击跨双击窗口

- **WHEN** 同一批输入中两次按下的事件时间相差超过 0.3 秒
- **THEN** 不触发 `DoublePressed`

### Requirement: 窗口 resize 标记全部活动 UIContext

窗口尺寸变化 SHALL 刷新客户区尺寸并标记所有活动 `UIContext` 的根，而非只标记默认根；没有默认上下文根时 SHALL 以 `UIInput.Root` 兜底标记。`UIInput.Pump` 的 resize 分支与 `UIInput.ProjectAll` 消费到的 resize 标记 MUST 使用同一全上下文刷新规则，且 resize 标记消费后 MUST NOT 重复触发解析。

#### Scenario: 多上下文 resize

- **WHEN** 两个独立 `UIContext` 都有活动根并消费到一次 resize 标记
- **THEN** 两个根都被标记并各完成一次布局解析，resize 标记被清除

#### Scenario: 仅非默认 kit 存在

- **WHEN** 只有非默认 `UIContext` 的根处于活动状态且收到 resize
- **THEN** 该活动根被刷新重算，不因默认上下文根为空而跳过
