## MODIFIED Requirements

### Requirement: 发送侧入队与批量 flush 调度

`AsyncHelper.Send(prefix, data)` SHALL 将消息写入按 prefix 的待发队列，MUST NOT 直接调用 `DzSyncData`。同步发送刷新系统 SHALL 在每个 Sync tick 执行一次（Immediate 调度），检查到期队列：同一 prefix 首次入队且无最近发送记录时，SHALL 在下一次系统更新发送；同一 prefix 的两次发送 MUST 间隔至少 0.07 秒。同一 prefix 内消息 MUST 保持入队顺序，不同 prefix MUST 相互独立。一次 flush 对每个 prefix MUST 最多执行一次 `DzSyncData`。队列清空后 SHALL 停止为该空队列生成载荷，但 MUST 保留该 prefix 的最近发送时间，使清空后 0.07 秒内重新入队的消息仍受最小发送间隔限制。

#### Scenario: 同帧合并

- **WHEN** 同一帧内对同一 prefix 调用多次 `AsyncHelper.Send`
- **THEN** 下一次同步刷新把这些消息合并为一条载荷发送

#### Scenario: 首次发送

- **WHEN** 队列此前为空且调用 `AsyncHelper.Send`
- **THEN** 下一次同步刷新立即发送，不受 0.07 秒间隔限制

#### Scenario: 限流

- **WHEN** 某 prefix 刚发送过
- **THEN** 0.07 秒内后续调度不发送该 prefix，即使中途队列曾清空后再次入队；满足间隔后再续发

## ADDED Requirements

### Requirement: 同步前缀注册与原生订阅分离

`SyncHelper.Register` 与 `Unregister` SHALL 只维护 prefix 到业务处理器的映射，MUST NOT 把业务处理器表当作原生订阅状态。每个 prefix 的原生同步订阅 SHALL 单独记录且最多调用一次 `DzTriggerRegisterSyncData`；同一 prefix 重复注册 MUST 只替换处理器；注销后再次注册 MUST NOT 重复调用原生订阅；初始化前登记的前缀在原生接口可用后 SHALL 补订阅一次。`TryRegisterNative` SHALL 仅在当前具备原生注册能力且该 prefix 已成功记录原生订阅时返回 true。

#### Scenario: 重复注册只更新处理器

- **WHEN** 对同一 prefix 连续调用 `Register` 两次
- **THEN** 业务处理器更新为最新回调，原生订阅接口只被调用一次

#### Scenario: 注销后重新注册

- **WHEN** 对已注册 prefix 调用 `Unregister` 后再次 `Register`
- **THEN** 处理器恢复生效，原生同步订阅不重复调用

#### Scenario: 原生接口不可用

- **WHEN** 原生同步注册接口不可用或尚未初始化
- **THEN** 仍保留本地业务处理器记录，`TryRegisterNative` 返回 false 且不记入已原生订阅集合
