# 总结：add-ui-keyboard-input（实施中）

## 结论

UI 键盘输入已按 Async tick 轮询 `DzIsKeyDown` 落地：94 键状态边沿生成 `KeyDown/KeyUp`，窗口失焦/聊天框打开时不采样并清空按下状态；不调用按键事件注册原生 API。SDK 全量回归 254/254，KKWE JIT 客户端键盘与过滤路径通过。

## 关键决策变化

- 最初按 xlik 的 `DzTriggerRegisterKeyEventByCode(null, key, status, false, callback)` 实现，但在 KKWE 上实测回调不稳定：干净构建下 null-trigger / 真实 trigger / `sync=true/false` / 字符串版 `DzTriggerRegisterKeyEvent` 均未触发；仅一次复杂组合构建出现过大量回调，无法复现。
- 同期发现具名 JASS 回调有宿主函数表上限（约 64 个），批量注册具名回调会崩；已给 `JassVM.Native.CreateNamedNativeCode` 增加按委托缓存。
- 改为 Async tick 轮询 `DzIsKeyDown`：`DzIsKeyDown` 在 KKWE 客户端稳定响应按下/松开；完全避开按键原生注册 API 与 YDWE 1.27 的 `0xc0000005` 风险。

## 改动

| 文件 | 改动 |
|---|---|
| `War3Frame/Src/Core/UI/UIKey.cs`（新增） | `UIKey` 94 键枚举（与 xlik `keyboard.lua` 逐项一致）、`UIKeyEvent` |
| `War3Frame/Src/Core/UI/UIInput.cs` | 轮询 `DzIsKeyDown`（`PollKeys`）；`EnableKeyEvents` 默认 false；`KeyDown/KeyUp` 事件门面；`IsKeyDown` 轮询；`Pump` 派发按键并过滤非本地玩家、隔离异常；`ResetDispatch` 清空按键状态 |
| `War3Frame/Src/Core/UI/UIContext.cs` | 新增 `KeyDown`/`KeyUp` 事件与内部触发方法 |
| `War3Frame/Library/Api/DzApi.cs` | 新增 `DzIsChatBoxOpen()`；新增 null-trigger `DzTriggerRegisterKeyEventByCode` 重载（框架不使用，留兼容） |
| `War3Frame/Library/JassVM/Native.cs` | `CreateNamedNativeCode` 按委托缓存具名 JASS 函数，避免宿主函数表上限 |
| `Projects/Regression/BacklogRuntimeRegression.cs` | 新增 7 条按键回归（派发、非本地过滤、异常隔离、无根丢弃、键码表、轮询路径断言、轮询不可用安全返回） |

## 验证

- SDK：Debug 254/254、Release 254/254（`Projects/Regression`）
- `openspec validate add-ui-keyboard-input --strict`：通过；`openspec validate --all --strict`：21/21
- KKWE 客户端（JIT，`run test -b`，临时验证代码已移除，`war3.exe` 已关闭）：
  - 按 A：`KEY-DOWN key=65 player=0 time=88.46`、`KEY-UP key=65 player=0 time=88.58`
  - 聊天框打开：`POLL-FILTER active=True chat=True`；聊天框内按 A 无按键事件
  - 关闭聊天框：`POLL-FILTER active=True chat=False`；Enter 产生 `KEY-DOWN/KEY-UP key=13`
  - 窗口失焦：`POLL-FILTER active=False chat=False` 后无按键事件
- 说明：自动合成输入（`SendInput`/`PostMessage`/`ForceUIKey`）在本环境不可用，客户端按键由用户手动按下验证。

## 未验证 / 剩余风险

- AOT/JIT 差异：轮询路径只包含托管逻辑与 `DzIsKeyDown`/`DzIsWindowActive`/`DzIsChatBoxOpen` 原生调用，不依赖运行时生成回调；AOT 与 JIT 为同一路径，未单独重复验证 AOT。
- 多人联机下键盘触发 `UISyncBridge` 提交意图的一致性未验证（由 P2 联机验证承接）。
- 轮询精度约 20ms（Async tick），极短点按可能漏检；按住不重复触发 `KeyDown`；每 Async tick 最多 94 次 `DzIsKeyDown` 调用，性能未压测。
- 未在 YDWE 1.27 环境实测（本变更目标宿主为 KKWE；不再调用 `DzTriggerRegisterKeyEventByCode`）。
