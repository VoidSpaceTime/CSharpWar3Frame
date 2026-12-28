# hotkey-command Specification

## Purpose

快捷键命令层：本地快捷键（含修饰键组合与玩家自定义键位）经同步通道驱动全客户端一致执行，并提供游戏内改键捕获与键位快照。

## Requirements

### Requirement: 快捷键绑定本地按键到同步命令

系统 SHALL 提供 `HotkeyHelper` 将命令以正整数 `commandId`、默认 `HotkeyKey`（主键 + 修饰键 `Shift/Control/Alt`）与命令处理器注册。按键事件 MUST 只由本地玩家触发、MUST 在按键回调中只发送同步协议消息，MUST NOT 直接写 ECS 状态或调用原生函数；命令处理器 SHALL 在所有客户端的同步解析流程中执行，并接收 `CommandId` 与 `SenderPlayerId`。

#### Scenario: 本地按键同步到所有客户端
- **WHEN** 两端注册相同 `commandId` 的处理器，本地玩家按下绑定键
- **THEN** 本地端发送 `hotkey|player|commandId` 同步消息一次，两端在同步 tick 都调用处理器且会话上下文中的 sender/commandId 一致

#### Scenario: 修饰键组合区分
- **WHEN** `Q` 绑定命令 A，`Ctrl+Q` 绑定命令 B
- **THEN** 按住/松开修饰键顺序不影响匹配；按 `Q` 只发送 A，按 `Ctrl+Q` 只发送 B，同一主键的不同修饰键组合可并存

#### Scenario: 按住与重复按键抑制
- **WHEN** 绑定键在未收到 KeyUp 前收到重复 KeyDown
- **THEN** 不重复发送同步命令；收到 KeyUp 后下一次 KeyDown 恢复触发

#### Scenario: 绑定约束与清理
- **WHEN** 使用重复 `commandId`、非正 `commandId`、空处理器注册，或调用 Unbind/Clear
- **THEN** 非法绑定抛出异常且不改变现有绑定；Unbind/Clear 后对应按键不再发送命令

#### Scenario: 未知命令与异常隔离
- **WHEN** 收到未注册 `commandId` 的消息，或处理器抛异常
- **THEN** 未知命令被忽略并输出诊断（同一命令一次）；处理器异常被现有同步分发边界隔离，不阻塞后续消息

### Requirement: 玩家本地自定义热键

系统 MUST 将“命令默认键位”与“本地玩家键位”分离：同步消息只包含 `commandId`，各客户端本地改键 MUST NOT 改变其他客户端或同步结果。系统 SHALL 提供本地改键、冲突处理、恢复默认与键位快照导入/导出能力；键位包含主键与修饰键组合。

#### Scenario: 本地改键只影响本机
- **WHEN** 玩家把命令 A 从 `Q` 改绑到 `E`（或改为 `Ctrl+E`）
- **THEN** 本地按新组合发送命令 A，按旧组合不再发送；另一端未改键仍按原键触发同一命令 A

#### Scenario: 组合键冲突策略
- **WHEN** 目标组合已被另一命令占用，调用改键并选择拒绝或互换
- **THEN** 拒绝策略不改动任何键位并返回失败；互换策略交换两条命令的完整组合且每个组合只对应一个命令；同一主键不同修饰键组合不算冲突

#### Scenario: 恢复默认与快照往返
- **WHEN** 修改键位（含修饰键组合）后导出快照、执行恢复默认，再导入该快照
- **THEN** 恢复默认后回到注册时的默认组合；导入快照后恢复到导出前的本地键位与修饰键，未知命令项被忽略

#### Scenario: 非法改键参数
- **WHEN** 对未注册 `commandId` 改键，或注册重复 `commandId` / 非正 `commandId` / 空处理器
- **THEN** 抛出异常或返回失败，不破坏现有键位表

### Requirement: 游戏内热键捕获

系统 SHALL 提供本地键位捕获入口用于游戏内改键界面：捕获期间暂停普通快捷键命令派发，下一次本地非修饰键 KeyDown 与当前按住的修饰键组成 `HotkeyKey` 交给回调且不发送同步命令；单独按 `Esc` 取消捕获并触发取消回调；仅按修饰键不结束捕获。

#### Scenario: 捕获下一个组合键
- **WHEN** 调用捕获入口后按住 `Ctrl` 再按下 `F`
- **THEN** 捕获回调收到 `Ctrl+F`，本次按键不发送任何同步命令；捕获结束后普通派发恢复

#### Scenario: 捕获取消与修饰键
- **WHEN** 捕获期间单独按下 `Esc`，或只按下/松开修饰键
- **THEN** 单独 `Esc` 不交给按键回调而是调用取消回调并结束捕获；只按修饰键不结束捕获

#### Scenario: 重复进入与非本地输入
- **WHEN** 捕获期间收到远程玩家按键事件，或重复调用捕获入口
- **THEN** 远程事件不影响本地捕获状态；重复调用按最后一次入口覆盖或拒绝（规则明确）且不发送同步命令
