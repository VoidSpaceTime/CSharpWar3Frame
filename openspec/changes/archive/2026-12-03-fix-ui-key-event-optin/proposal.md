# 提案：UI 按键事件改为显式开启（fix-ui-key-event-optin）

## 元信息

- **Change ID**：`fix-ui-key-event-optin`
- **提案等级**：`light`
- **复盘强度**：`R0`
- **状态**：`已实施`
- **日期**：2026-12-03
- **目标一句话**：DzAPI 各事件组独立探测；按键事件默认不注册，由项目显式开启。

## Why

2026-12-03 客户端验证发现两件事：

1. **原版 1.27（无插件）**：所有 DzAPI 指针为 `0x0`。原实现只在鼠标函数上做一次探测，一旦鼠标存在就继续注册按键，导致后续环境崩溃。
2. **YDWE 启动环境**：指针全部非零（`0x6DDFxxxx`），鼠标/滚轮/窗口事件调用正常，但 `DzTriggerRegisterKeyEventByCode` 调用即触发 `0xc0000005`（coreclr AV），进程直接退出。

指针探测无法区分「存在且可用」与「存在但会崩」，因此不能靠 `GetNativeFunction != 0` 判断按键可用性。重装 KKWE 后现象不变（`Vendor\we` 的 exe 仍为 2026-09-16 版本）。

## What Changes

| 项 | 改动 |
|---|---|
| K1 | `UIInput.RegisterNative` 改为按事件组独立探测：pointer / move / wheel（含 `DzGetWheelDelta`）/ resize / key |
| K2 | 缺失的组跳过并输出一行诊断，不再整体放弃或整体注册 |
| K3 | 新增 `UIInput.EnableKeyEvents`，默认 `false`；仅在显式开启时才注册按键 |
| K4 | 按键存在但未启用时输出提示，鼠标输入不受影响 |

## Non-Goals

- 不修复 YDWE 侧 JAPI 实现（属外部工具）。
- 不改 `DzApi` 绑定层签名。
- 不移除 `RegisterKeys` 代码路径，保留给可用环境。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 受影响：`Src/Core/UI/UIInput.cs` |
| `War3Frame.Generator/` | 不受影响 |
| `FrameBuild/` | 不受影响 |
| `CSharpWar3Frame/` | 不受影响 |
| `Projects/` | 不受影响；需要键盘输入的项目自行设置 `EnableKeyEvents = true` |

## 验收标准

1. 原版 1.27 直接启动：所有 DzAPI 为 0，`War3Init` 完成，不抛异常。
2. YDWE 启动、`EnableKeyEvents=false`：`War3Init` 完成，客户端存活，无崩溃事件。
3. YDWE 启动、`EnableKeyEvents=true`：复现按键注册崩溃（证明默认关闭是必要的）。
4. `build`/`runtime` 组回归通过。

## 风险与回滚

- 按键输入在默认配置下不可用；需要键盘的 UI 必须显式开启并在目标环境验证。
- 回滚：删除 `EnableKeyEvents` 守卫，恢复无条件注册（会重新引入崩溃）。

## 分级判定

- 影响范围：`War3Frame` 单文件。
- 风险等级：低（可选能力开关）。
- 可逆性：高。
- 是否跨项目：否。
