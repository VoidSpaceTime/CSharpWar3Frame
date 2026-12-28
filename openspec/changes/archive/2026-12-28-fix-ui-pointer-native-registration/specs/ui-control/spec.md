## MODIFIED Requirements

### Requirement: UI 原生事件按组独立探测
UI 输入 SHALL 对指针、移动、滚轮、窗口缩放与按键五组原生事件分别探测可用性；某组不可用时 MUST 只跳过该组并输出诊断，MUST NOT 因单组缺失放弃全部注册，也 MUST NOT 在未探测的情况下注册该组。客户端尺寸读取 SHALL 仅在 `DzGetClientWidth` 与 `DzGetClientHeight` 均可用时执行；任一缺失时保持当前默认值或上次值，MUST NOT 调用无效原生函数。指针、移动、滚轮与窗口缩放 SHALL 与按键一致，在 JASS trigger action 上下文中以真实 trigger + 字符串函数名版原生注册（`sync=false`）接入具名回调；MUST NOT 使用 `*ByCode` 注册路径。

#### Scenario: 原版客户端
- **WHEN** 客户端未注入 DzAPI，所有事件函数及客户端尺寸函数地址为 0
- **THEN** 全部事件组跳过，客户端尺寸保持默认值，输出诊断，`War3Init` 与主计时器照常启动

#### Scenario: 部分事件可用
- **WHEN** 指针、移动、滚轮、缩放可用而按键不可用
- **THEN** 前三组正常注册，按键组跳过并输出诊断

#### Scenario: 尺寸函数部分可用
- **WHEN** `DzGetClientWidth` 可用而 `DzGetClientHeight` 不可用
- **THEN** 不更新尺寸缓存，不调用无效函数，事件组探测继续

#### Scenario: 字符串函数名注册路径
- **WHEN** 客户端支持指针/移动/滚轮/缩放字符串函数名版注册
- **THEN** 在 trigger action 内以 `sync=false` 与具名 JASS 回调注册，真实鼠标与窗口缩放事件只入队等待 Async tick 派发
