# 提案：缺少 YDWEConfig 时直接启动客户端（launch-client-without-ydwe）

## 元信息

- **Change ID**：`launch-client-without-ydwe`
- **提案等级**：`light`
- **复盘强度**：`R0`
- **状态**：`已实施`（用户 2026-12-03 指示「按你怎么启动游戏的来」）
- **目标一句话**：没有 `bin/YDWEConfig.exe` 时，`run` 直接拉起 `war3.exe -window -loadfile <map>`，不再配置校验失败或启动失败。

## Why

本机 WE 目录只有 `KKWE.exe`，没有 `bin/YDWEConfig.exe`：

- `ValidateConfig` 原先把 `YDWEConfig.exe` 视为必需，配置直接判无效。
- `LaunchAdditionalAsync` 只走 `YDWEConfig -launchwar3`，缺失就报「启动器不存在」。

而实际验证一直是直接 `war3.exe -window -loadfile`。此变更把这个做法固化进 CLI。

## What Changes

| 项 | 改动 |
|---|---|
| Y1 | `ValidateConfig` 不再要求 `bin/YDWEConfig.exe`；仍要求 WE 目录含 `WE.exe` 或 `KKWE.exe` |
| Y2 | `LaunchAdditionalAsync` 在缺少 `YDWEConfig.exe` 时直接启动 `war3.exe`，只确认进程创建成功，不等待退出、不读输出 |
| Y3 | 新增 `UsesDirectClientLaunch` 供回归断言；直接启动模式必须提供地图路径 |
| Y4 | `build` 组用例改为：缺启动器被接受且选择直接启动；启动器存在时走原路径 |

## Non-Goals

- 不改 `multi` 的多开语义（直接启动模式下逐次拉起）。
- 不实现启动前关闭既有客户端（已记入 `AGENTS.md` 的客户端验证约定）。
- 不改 `YDWEConfig` 存在时的退出码判定（见 `fix-launcher-exit-code`）。

## Impact

| 区域 | 影响 |
|---|---|
| `FrameBuild/` | 受影响：`ApplicationBuilderExtensions.ValidateConfig`、`Run.cs` 启动分支 |
| `CSharpWar3Frame/` | 无代码改动；配置校验放宽，`run` 可在无 YDWE 环境启动 |
| `War3Frame/` | 不受影响 |
| `War3Frame.Generator/` | 不受影响 |
| `Projects/` | `Regression` 更新 `config-and-bounded-multi` 断言 |

## 验收标准

1. 缺少 `YDWEConfig.exe` 时配置校验通过，`UsesDirectClientLaunch` 为 true。
2. 启动器存在时行为与之前一致，`build` 组全绿（10/10）。
3. 直接启动模式缺地图路径时明确失败。

## 风险与回滚

- 直接启动不接管客户端退出，CLI 无法知道客户端是否真正进入游戏；仅用于本机验证场景。
- 回滚：恢复 `ValidateConfig` 的启动器必需项与 `LaunchAdditionalAsync` 的单一分支。

## 分级判定

- 影响范围：`FrameBuild/` 两处 + 一个回归用例。
- 风险等级：低。
- 可逆性：高。
- 是否跨项目：否。
