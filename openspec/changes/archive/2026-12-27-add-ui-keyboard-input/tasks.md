# 任务：add-ui-keyboard-input

## 0. 提案与审核

- [x] 0.1 用户确认开放问题（目标客户端宿主为 KKWE；首版不做 long press）
- [x] 0.2 用户批准提案后再进入实施
- [x] 0.3 客户端实测后确认改方案：原生按键回调注册不稳定，改为 Async tick 轮询 `DzIsKeyDown`

## 1. 绑定与轮询

- [x] 1.1 `DzApi` 新增 `DzIsChatBoxOpen()`；保留既有按键注册方法兼容
- [x] 1.2 `UIInput` 按键可用性探测改为 `DzIsKeyDown` / `DzIsWindowActive` / `DzIsChatBoxOpen`
- [x] 1.3 `UIInput.PollKeys`：Async tick 轮询 94 键、窗口/聊天框过滤、清空状态、状态边沿入队 `KeyDown/KeyUp`
- [x] 1.4 不调用 `DzTriggerRegisterKeyEventByCode` / `DzTriggerRegisterKeyEvent`
- [x] 1.5 `JassVM.Native.CreateNamedNativeCode` 按委托缓存具名 JASS 函数，避免宿主函数表上限

## 2. 派发与公共 API

- [x] 2.1 新增 `UIKey`（94 键，与 xlik 表对齐）与 `UIKeyEvent`
- [x] 2.2 `UIContext` 增加 `KeyDown`/`KeyUp`；`UIInput` 增加默认上下文静态门面
- [x] 2.3 `UIInput.Pump` 接入 `KeyDown/KeyUp` 本地玩家过滤与异常隔离
- [x] 2.4 新增 `UIInput.IsKeyDown`（原生不可用安全返回 false）

## 3. 回归与验证

- [x] 3.1 SDK 回归：按键派发、非本地玩家过滤、无根丢弃、异常隔离、键码表、轮询路径断言、`IsKeyDown` 安全路径
- [x] 3.2 Debug/Release 全量回归 254/254
- [x] 3.3 `openspec validate add-ui-keyboard-input --strict` 与 `--all --strict` 通过
- [x] 3.4 KKWE 客户端验证（JIT，`run test -b`）：`EnableKeyEvents=true` 下按 A 产生 `KEY-DOWN key=65` / `KEY-UP key=65`；聊天框打开期间 A 不产生事件；关闭聊天框后 Enter 产生 13 down/up；窗口失焦（`DzIsWindowActive=false`）后按键不再产生事件
- [x] 3.5 AOT/JIT 等价确认：轮询路径为纯托管逻辑 + `DzIsKeyDown` 等原生调用，不依赖运行时生成回调，AOT 与 JIT 同路径；多人联机键盘+同步复验由 P2 联机验证承接
- [x] 3.6 写 `summary.md` 并归档
