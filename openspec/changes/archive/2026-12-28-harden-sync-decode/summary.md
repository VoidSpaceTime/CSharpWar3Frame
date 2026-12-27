# 总结：harden-sync-decode（R6）

## 结论

同步入站解码加固完成：新增非抛 `TryDecode` / `TryDecodeInt`；`Decode` 与 `DecodeFloat` 失败时记录诊断并返回空数组/0，不再抛异常；`Dispatch` 与 `EnqueuePayload` 丢弃含空字段的畸形单条消息并记录，不进入处理器。Debug/Release 全量回归 256/256。

## 改动

| 文件 | 改动 |
|---|---|
| `War3Frame/Src/Core/Sync/SyncHelper.cs` | 新增 `TryDecode`、`TryDecodeInt`、样本截断辅助；`Decode`/`DecodeFloat` 改为失败记录并返回空数组/0；`Dispatch` 与 `EnqueuePayload` 校验单条消息结构并丢弃畸形；`ResetForTests` 重置解码告警标记 |
| `Projects/Regression/BacklogRuntimeRegression.cs` | 新增 `SYNC-decode-validation`、`SYNC-malformed-message-dropped` 两条回归 |

## 行为变化

- `SyncHelper.Decode`：null/空串/空字段（`a|`、`|a`、`a||b` 等）→ 记录一次诊断并返回空数组；合法输入结果不变。
- `SyncHelper.DecodeFloat`：非法文本 → 记录一次诊断并返回 `0f`（原先抛 `FormatException`）；合法输入结果不变。
- `SyncHelper.Dispatch` / `EnqueuePayload`：畸形单条消息被丢弃并记录一次诊断，处理器不调用；同批合法消息继续处理。
- 新增 `TryDecode`（格式校验）与 `TryDecodeInt`（不变区域整数解析）。

## 验证

- SDK：Debug 256/256、Release 256/256（新增 2 条，共 256）
- `openspec validate harden-sync-decode --strict`：通过；`openspec validate --all --strict`：21/21
- 未启动 War3；本变更只影响托管解码与入站校验。

## 剩余风险

- 行为变化需要外部调用方知悉：依赖 `Decode` 抛异常或 `DecodeFloat` 抛 `FormatException` 的旧代码改为读返回值/空数组/0。
- 自定义前缀若故意发送含空字段的单条消息会被丢弃（与既有协议"单条消息不含空字段"一致）。
- 解码告警按类别只记录一次，后续畸形样本不再输出；如需逐条审计需另加采样/限流日志。
- 验证期间 build 组出现过一次偶发失败（`pack-mode-is-obj` / `we-unchanged-map-refreshes-staging` 各一次，重跑及连续两轮均 32/32 通过），与本变更无关，记录为观察项。
