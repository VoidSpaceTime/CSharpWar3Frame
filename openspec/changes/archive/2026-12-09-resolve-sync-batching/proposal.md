# 提案：同步批量发送与 `||` 协议冲突收敛

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R1 Focused`（协议契约 + 发送时序）
- 来源：同步模块 S5（批量/限流）；替代挂起的 `batched-sync-send`

## Why

`AsyncHelper.Send` 每次直接调用一次 `DzSyncData`，同帧多次发送会产生多次原生调用；War3 1.27 的同步频率/长度限制在高频 UI 操作下可能丢消息。同时，`entity-sync-identity` 中「不含未来外层批量消息使用的分隔符」与批量方案使用 `||` 的表述互相冲突，导致 `batched-sync-send` 长期挂起。

## What Changes

**协议收敛（MODIFIED `entity-sync-identity`）**

- 明确允许批量外层：外层 `||` 分隔多条消息，内层单条仍用 `|` 分隔字段。
- 约束单条消息文法：动作/参数非空且不得包含 `|`，因此单条消息自身不会出现 `||`。
- `SyncHelper.Encode` 对空动作、空参数、含 `|` 参数抛 `ArgumentException`；前缀与入队消息同样拒绝分隔符。

**批量发送（ADDED `sync-transport`）**

- `AsyncHelper.Send` 改为写入按 prefix 的待发队列，不再即时调用原生发送。
- 新增 `SyncFlushSystem`（`Interval`，order 250）：每个 tick 调用 `SyncHelper.FlushDue(Tick.time)`。
- 同一 prefix 每 0.07s 最多发送一次；首次消息在下一次系统更新即发送；队列为空后无额外调度。
- 一次 flush 对每个 prefix 最多一条 `DzSyncData`，载荷上限 512 字符；超出的消息留在队列下一轮续发；单条自身超限原样发送。
- 单 prefix 队列上限 64 条，超限丢弃最旧并记录诊断。
- 接收侧 `OnSyncReceived` 先按 `||` 拆分，再逐条按 `|` 解析分发；空片段跳过；单条数据行为不变。
- `AsyncHelper` / `SyncHelper` 公开方法签名不变。

## Non-Goals

- 不做同帧相同消息去重。
- 不做单机降级（本地直执行）。
- 不改变 `Decode` 的字段解析语义，也不新增请求组件。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `SyncBatch`、`SyncHelper` 队列/限流、`AsyncHelper` 入队、`SyncFlushSystem` |
| `War3Frame.Generator/` | 自动注册新系统 |
| `FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 `SYNC-batch-transport` |

## Capabilities

- Modified Capabilities：`entity-sync-identity` 明确批量外层分隔符与单条消息文法。
- Added Capabilities：`sync-transport` 批量发送、限流、长度上限与接收拆分。

## 验收标准

1. 同帧多次 `Send(prefix, ...)` 在下一次系统更新合并为一条载荷。
2. 载荷超过 512 字符时后续消息下一轮续发；单条超限原样发送。
3. 单 prefix 队列上限 64；接收端逐条分发且跳过空片段。
4. `correctness` 82/82；Debug/Release 全量 185/185。
5. `openspec validate resolve-sync-batching --strict` 通过。

## 风险与回滚

- 发送延迟：从即时发送变为最多一个 tick（约 10ms）延迟；UI 操作类语义可接受。
- 非原生环境没有真实发送出口，队列只保留可观测行为；测试通过注入出口验证。
- 回滚：恢复 `AsyncHelper.Send` 直发与 `OnSyncReceived` 单消息分发，删除 `SyncFlushSystem` 与 `SyncBatch`。
