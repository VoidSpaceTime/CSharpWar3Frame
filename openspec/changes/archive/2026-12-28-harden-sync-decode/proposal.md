# 提案：加固同步解码容错（R6）

## 元信息

- **Change ID**：`harden-sync-decode`
- **提案等级**：`light`
- **复盘强度**：`R2 Targeted`（技术正确性 + 通信信任边界）
- **状态**：待审核
- **创建**：2026-12-27
- **来源**：backlog R6（同步数据来自其他玩家，属于信任边界）

## Why

同步数据来自其他玩家，属于不可信输入。当前解码路径：

1. `SyncHelper.Decode` 直接 `Split('|')`，不校验空字段；`"a|"`、`"|a"`、`"a||b"` 等畸形文本能进入业务处理器。虽然 `Dispatch` 会捕获处理器异常，但无效数据仍会被分发。
2. `SyncHelper.DecodeFloat` 在非法文本上抛 `FormatException`，依赖回调抛异常被捕获，失败语义是异常而不是显式丢弃。
3. 没有面向文本字段的 `TryDecode` 与整数 `TryDecodeInt`，调用方只能自己拆字符串。

## What Changes

1. **非抛解码 API**
   - 新增 `SyncHelper.TryDecode(string? data, out string[] fields)`：null/空串、任意空字段（前导/尾随/连续 `|` 拆分后的空串）返回 `false`，不抛异常；合法文本返回 `true` 并给出字段数组。
   - 新增 `SyncHelper.TryDecodeInt(string? encoded, out int value)`：不变区域 `int.TryParse`，失败返回 `false`。
   - 保留既有 `TryDecodeFloat`、`TryBase36ToInt`、`TryDecodeEntity` 语义。
2. **旧解码入口改为失败丢弃并记录（签名不变）**
   - `Decode(string data)`：改为经 `TryDecode` 校验；失败时记录一次诊断（样本截断）并返回空数组，不再把畸形结构交给处理器；合法输入结果与之前一致。
   - `DecodeFloat(string encoded)`：改为非法时记录一次诊断并返回 `0f`，不再抛 `FormatException`；合法输入结果一致。
   - 诊断按类别一次性警告（避免恶意输入刷屏），消息含类别与截断样本。
3. **入站消息结构校验**
   - `SyncHelper.Dispatch` 与 `EnqueuePayload` 对单条消息做 `TryDecode` 结构校验；含空字段或空串的消息 MUST 被丢弃并记录，不进入业务处理器/入站队列。
   - 合法单字段消息（如 `"open"`）与既有 `|` 多字段格式行为不变。
4. **回归**
   - 新增 SDK 回归：`TryDecode` 合法/非法（null、空串、前导/尾随 `|`、`a||b`、`|`）；`Decode` 畸形返回空且不抛；`DecodeFloat` 畸形返回 0 且不抛；`TryDecodeInt` 合法/非法；`Dispatch`/`EnqueuePayload` 丢弃畸形消息且不调用处理器、合法消息照常处理。

## Non-Goals

- 不改同步批量外层 `||` 拆分规则、发送限流、队列上限。
- 不改 `Encode` / `EncodeFloat` / `EncodeInt` / `EncodeEntity` 行为。
- 不改实体 token 协议（`TryDecodeEntity` 已是非抛）。
- 不引入整条同步协议版本号或加密/签名。

## Capabilities

### Modified Capabilities

- `entity-sync-identity`：修改"同步数值提供非抛异常解析"（`DecodeFloat` 失败改为记录并返回 0；新增 `TryDecodeInt`）；新增"同步文本解码与入站结构校验"（`TryDecode`/`Decode` 失败语义、入站畸形消息丢弃并记录）。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `Src/Core/Sync/SyncHelper.cs` 解码与入站校验 |
| `War3Frame.Generator/` | 不受影响 |
| `FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/Regression/` | 新增解码容错与入站校验回归；更新既有解码断言 |
| `Vendor/`、模型/资源 | 不受影响 |

## 验收标准

1. `TryDecode` 对 null/空串/空字段返回 false 且不抛异常；合法文本返回 true 且字段一致。
2. `Decode` 畸形输入返回空数组并记录诊断、不抛异常；合法输入结果不变。
3. `DecodeFloat` 畸形输入返回 0 且不抛异常；合法输入结果不变；`TryDecodeInt` 行为对称。
4. `Dispatch` / `EnqueuePayload` 丢弃畸形单条消息且不进入处理器；合法消息不受影响。
5. Debug/Release 全量回归不下降（基线 254/254）；`openspec validate harden-sync-decode --strict` 与 `--all --strict` 通过。

## 风险与回滚

- **行为变化**：`Decode`/`DecodeFloat` 不再抛异常，外部调用方若依赖 `FormatException` 需改读返回值；失败数据变为空数组/0，处理器应按字段数/有效性判断丢弃。需要单独批准。
- **入站校验误杀风险**：自定义前缀若使用空字段/空串作为合法数据会被丢弃；按既有协议规约（单条消息 MUST NOT 含空字段）应无合法用法受影响。
- **回滚**：恢复 `Decode`/`DecodeFloat` 旧实现、移除结构校验与新增 TryDecode 方法。
