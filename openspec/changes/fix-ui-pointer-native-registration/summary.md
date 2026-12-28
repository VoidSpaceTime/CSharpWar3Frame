# 总结：fix-ui-pointer-native-registration

## 结论

修复 KKWE 下真实 OS 鼠标/滚轮/移动/窗口缩放原生回调不触发：`UIInput` 的指针事件从 `*ByCode` + `DzAction` + `sync=true` 改为与键盘一致的字符串函数名版原生注册（真实 trigger、trigger action 上下文、具名 JASS 回调、`sync=false`），延后到首个 Sync tick 注册以避免地图初始化期间重入，并修正鼠标坐标整数除法为浮点除法。真实客户端验证键盘回调、鼠标移动/进入/离开/按下/松开/双击/滚轮与窗口 resize 均生效。

## 改动

| 文件 | 改动 |
|---|---|
| `War3Frame/Src/Core/UI/UIInput.cs` | 探测改用字符串函数名版 `DzTriggerRegisterMouseEvent` / `MouseMoveEvent` / `MouseWheelEvent` / `WindowResizeEvent`；`RegisterPointerEventsDeferred` 在首个 Sync tick 执行 `RegisterPointerEvents`（trigger action 内创建 trigger、`War3.GetOrCreateNamedCodeName` 具名回调、`sync=false`）；`EnqueuePointer` 坐标改为 `(float)mouse / width`；新增 `TryGetNamedCallback` |
| `Projects/Regression/BacklogRuntimeRegression.cs` | 新增 `UI-pointer-event-registration-path` 源码回归（不使用 ByCode、字符串函数名 + `sync=false`、具名回调） |

## 诊断过程与证据

- 真实 OS 操作日志对比：`DzIsKeyDown`/`DzGetMouseXRelative` 轮询能看到输入，但 `KEY-CB`/`INPUT-RAW` 回调 0 次；多次验证确认游戏窗口处于激活并暂停/聊天框状态区分后，定位到 `ByCode` 路线在 KKWE 上不触发（键盘此前已证实，鼠标同源）。
- 改为字符串函数名版后：最小隔离客户端（pid 43712）日志：
  - `KEY-DOWN raw=65 player=0 time=1.22` / `KEY-UP raw=65 ...`（A 键；以及 `raw=18` Alt）
  - `INPUT-MOUSE-ENTER`、5 次 `INPUT-MOUSE-MOVE`、`INPUT-MOUSE-UP`、随后 `INPUT-MOUSE-DOWN`/`UP` 多次
  - `INPUT-MOUSE-DOUBLE` ×3
  - `INPUT-MOUSE-WHEEL delta=120` ×4、`delta=-120` ×13
  - `INPUT-MOUSE-EXIT`
- 程序化 resize（pid 21044）：`INPUT-CALL-RESIZE ret=True` → `INPUT-RESIZE layoutResolve=2`，确认 `DzTriggerRegisterWindowResizeEvent` 字符串回调生效。
- 发现并修复坐标整数除法 bug：原 `mx / width * 0.8f` 得 0，现在 `(float)mx / width * 0.8f`（日志 x=0.467 等）。
- 期间排查记录：控制台窗口焦点、聊天框打开过滤（`DzIsChatBoxOpen` 时按键被预期丢弃）、失焦暂停导致日志停止更新；这些属于测试环境/行为，不是缺陷。

## 验证

- SDK：Debug 261/261、Release 261/261（新增 1 条 pointer 注册回归）
- `openspec validate fix-ui-pointer-native-registration --strict` 通过；`--all --strict` 22/22
- KKWE 客户端最终代码 `run test -b`（JIT）与 `run test -r`（AOT）均 `War3 test client started`、`SLICE DONE PASS`、`MPV-ACTIVE active=True`（pid 15364 / 22408）
- 临时 `InputProbeScenario` 已删除；`war3.exe` 已关闭

## 剩余风险

- 字符串函数名注册依赖 trigger action 上下文与 JASS trigger execute 行为；若后续宿主不执行 bootstrap action，输入注册会静默失败（仅 0 句柄/空函数名有诊断）。
- `RegisterPointerEventsDeferred` 依赖首个 Sync tick；若 War3Init 后主 tick 未启动，指针事件不会注册。
- 真实拖拽（按住左键移动期间 DragStart/Drag/DragStop）未单独加日志区分，但鼠标 press/move/up 回调均已证实；其语义仍由既有 UI 注入回归覆盖。
- 此前最小隔离测试中手动最大化/还原未观察到 `INPUT-RESIZE`，程序化 `DzChangeWindowSize` 可触发；真实拖拽窗口边框的 resize 需在正常地图环境再确认（P3.2 仍建议人工复测）。
