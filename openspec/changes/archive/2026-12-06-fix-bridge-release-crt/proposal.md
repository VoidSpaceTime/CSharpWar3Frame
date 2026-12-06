# 提案：BridgeToJIT 改为 Release 构建（fix-bridge-release-crt）

## 元信息

- **Change ID**：`fix-bridge-release-crt`
- **提案等级**：`light`
- **复盘强度**：`R0`
- **状态**：`已实施`
- **日期**：2026-12-06
- **目标一句话**：用 Release|Win32 重编 JIT 桥并替换 Template，消除对调试版 CRT 的依赖。

## Why

backlog B2：`FrameBuild/Template/BridgeToJIT.dll` 与 `BridgeToJIT/.build/Debug/BridgeToJIT.dll` 都导入 `VCRUNTIME140D.dll`、`ucrtbased.dll`。这两个是 Visual Studio 附带的调试版 CRT，不可再发行。

后果：在没有安装 VS（或缺少这两个 DLL）的机器上，callback 里的 `LoadLibraryA` 返回 0，直接 `return`，游戏内没有任何提示，JIT 路径静默失效。

本机 `System32`/`SysWOW64` 恰好存在这两份 DLL，所以之前能跑；换机即失败。

## What Changes

| 项 | 改动 |
|---|---|
| R1 | 以 Release\|Win32 重新编译 `BridgeToJIT` |
| R2 | 替换 `FrameBuild/Template` 的 `BridgeToJIT.dll`、`BridgeToJIT.runtimeconfig.json`、`BridgeToJIT.deps.json`、`Ijwhost.dll` |
| R3 | `build` 组新增 `bridge-template-release-crt`：断言 Template 不含调试版 CRT 且含 `VCRUNTIME140.dll` |

## Non-Goals

- 不改 `Run.cs` 的查找顺序（本机仍优先 `.build\Debug`，便于调试 C++ 桥）。
- 不要求目标机器安装 VC++ Redistributable（`VCRUNTIME140.dll` 通常随系统或运行库提供）。
- 不处理 `.build/Debug`（gitignore 内的本地产物）。

## Impact

| 区域 | 影响 |
|---|---|
| `FrameBuild/` | 受影响：`Template/BridgeToJIT.dll` 等三个二进制 |
| `CSharpWar3Frame/` | 无改动 |
| `War3Frame/` | 不受影响 |
| `War3Frame.Generator/` | 不受影响 |
| `Projects/` | `Regression` 新增 1 个 build 用例 |

## 验收标准

1. `FrameBuild/Template/BridgeToJIT.dll` 不导入 `VCRUNTIME140D.dll` / `ucrtbased.dll`，导入 `VCRUNTIME140.dll`。
2. `build` 组全绿（12/12）。
3. JIT 客户端实跑（`run test -b`）：载荷正常加载。**需用户批准后执行**。

## 风险与回滚

- 编译来自本机 VS 18 Insiders 的 MSVC 14.52；若目标环境依赖特定工具集版本需重新评估。
- 回滚：`git checkout` 恢复 Template 三个二进制。

## 分级判定

- 影响范围：`FrameBuild/Template` 二进制 + 一个回归用例。
- 风险等级：中（发布产物变化）。
- 可逆性：高。
