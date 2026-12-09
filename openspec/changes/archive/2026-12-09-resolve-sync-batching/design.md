# 设计：同步批量发送与分隔符协议

## 1. 协议分层

```text
批量载荷:  m1||m2||m3
单条消息:  action|arg1|arg2
```

- `||` 只属于外层批量层，`|` 只属于内层字段层。
- 单条消息文法：动作与每个参数非空，且都不含 `|`；因此单条消息不可能包含 `||`。
- `SyncHelper.Encode` 与发送入口负责拒绝破坏该文法的输入，接收端按 `||` 拆分后仍可用 `|` 安全解析。

## 2. 发送队列

```text
AsyncHelper.Send(prefix, data)
  -> SyncHelper.Enqueue(prefix, data)         // 追加，不清空旧队列

SyncFlushSystem.OnUpdate (每个 tick, order 250)
  -> SyncHelper.FlushDue(Tick.time)
       -> 对每个非空 prefix：
            now - lastFlush < 0.07s ? 跳过 : FlushPrefix
       -> FlushPrefix 最多发送一条载荷
```

- 首次消息没有 `lastFlush` 记录，下一次系统更新立即发送。
- 同帧后续消息在首次 flush 前入队，与首条合并。
- flush 后队列仍有剩余时记录 `lastFlush`，0.07s 内不再发送。
- 队列清空时移除 `lastFlush` 与队列项；没有常驻定时器。

## 3. 长度与积压

- `SyncBatch.BuildPayload` 顺序拼接，总长不超过 512 字符；放不下的消息留队列。
- 单条自身超过 512 字符时原样发送，不破坏字段结构。
- 单 prefix 队列超过 64 条时丢弃最旧一条并输出诊断，避免异常路径无限增长。

## 4. 接收

```text
OnSyncReceived
  -> SyncHelper.DispatchPayload(prefix, data, player)
       -> SyncBatch.SplitPayload(data)         // 按 "||" 拆分，跳过空片段
       -> Dispatch(prefix, message, player)    // 既有处理器，每条一次
```

不含 `||` 的数据拆分为单条，行为与引入批量前一致。

## 5. 兼容性

- `AsyncHelper.Send/SendAction`、`SyncHelper.Register/Unregister/Encode/Decode/EncodeEntity` 公开签名不变。
- wire format 增加外层批量能力，两端必须同版本部署。
- `Events/UI` 仍通过 `UISyncBridge`，其消费处理器会逐条收到消息。

## 6. 验证

- 纯函数：合并、512 截断续发、单条超限、空片段跳过。
- 队列：同帧合并、首次 flush、0.07s 限流、续发、64 条上限。
- 语法：空参数、含 `|` 参数、含 `||` 消息被拒绝。
- 全量：Debug/Release 185/185。
