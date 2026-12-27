# 总结：event-driven-ui-keyboard

## 结论

UI 键盘输入从 Async tick 轮询改回事件驱动：在 JASS trigger action 上下文中，用真实 trigger + 字符串函数名版 `DzTriggerRegisterKeyEvent(trigger, key, status, false, funcName)` 为 94 键注册两个共享具名回调（按下/松开）；回调过滤窗口/聊天框后写入 `UIInputQueue`。KKWE 客户端验证多键按下/松开与聊天框过滤通过，SDK 回归 256/256。

## 原因与试验证据

KKWE 客户端对照实验（三个键分别测试三条路径）：
- 字符串函数名版 `DzTriggerRegisterKeyEvent(真实 trigger, key, 1/0, false, 名字)`（trigger action 内注册）→ 生效（`EV-STR-DOWN/UP key=65 player=0`）
- `DzTriggerRegisterKeyEventByCode(null, key, 1/0, false, DzAction)` → 未触发
- `DzTriggerRegisterKeyEventByCode(..., 匿名 Action)` → 未触发

因此采用字符串函数名版；`War3.GetOrCreateNamedCodeName(Action)` 复用 `CreateJassFunction` 与委托缓存，两个共享回调名避免 94×2 具名函数与宿主 64 个上限问题。

## 改动

| 文件 | 改动 |
|---|---|
| `War3Frame/Library/JassVM/Native.cs` | 具名回调创建时记录函数名缓存；新增内部 `GetOrCreateNamedCodeName(Action)` |
| `War3Frame/Src/Core/UI/UIInput.cs` | 移除 `PollKeys`/`_keyStates`；新增 `RegisterKeys`（trigger action 内创建按键 trigger、注册 94 键按下/松开）、原生回调过滤入队；可用性探测改为 `DzTriggerRegisterKeyEvent`/`DzGetTriggerKey`/`DzGetTriggerKeyPlayer`/`DzIsWindowActive`/`DzIsChatBoxOpen` |
| `Projects/Regression/BacklogRuntimeRegression.cs` | `UI-key-polling-path` 替换为 `UI-key-event-registration-path` 源码断言 |

## 验证

- SDK：Debug 256/256、Release 256/256
- `openspec validate event-driven-ui-keyboard --strict` 通过；`--all --strict` 22/22
- KKWE 客户端（`run test -b`，临时验证代码已清理，`war3.exe` 已关闭）：
  - 初始化：`key api: event=True key=True chat=True active=True`
  - 多键：48 对 KeyDown/KeyUp（96 条事件），覆盖 A/Q/W/E/数字/F1–F3/方向键/符号等；多键同时按下各自独立 down/up
  - 聊天框：打开聊天框后打字不再产生任何 `KEY-DOWN/KEY-UP`（事件计数保持不变）
  - 日志：`%TEMP%\war3frame-client-44560.log`

## 剩余风险

- 窗口失焦过滤未在事件驱动版本单独复测（回调内使用 `DzIsWindowActive()`，与已验证可用的原生函数/轮询版本同判断）。
- 字符串函数名注册依赖在 JASS trigger action 内执行；若未来宿主不执行 bootstrap trigger action，按键注册会静默失败（当前有 0 句柄/名称失败诊断，但触发执行失败无诊断）。
- 94 键×2 次注册在启动时一次完成；未压测注册耗时。
- 不再使用 `DzIsKeyDown` 作为主要按键采集（仅保留 `IsKeyDown` 修饰键查询）。
- 相关 `guard-native-zero-handles` 提案仍待排期（其中包含本路径 0 句柄防护）。
