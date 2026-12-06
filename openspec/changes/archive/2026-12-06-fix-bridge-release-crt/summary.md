# 总结：fix-bridge-release-crt

## 结论

`FrameBuild/Template/BridgeToJIT.dll` 换成 Release|Win32 构建，不再依赖调试版 CRT；干净机器上不会再因 `LoadLibraryA` 失败而静默丢失 JIT 路径。

## 改动

| 项 | 内容 |
|---|---|
| 编译 | `vcvarsall.bat x86` + `MSBuild`，`Configuration=Release / Platform=Win32` |
| 替换 | `FrameBuild/Template` 的 `BridgeToJIT.dll`、`BridgeToJIT.runtimeconfig.json`、`BridgeToJIT.deps.json`、`Ijwhost.dll` |
| 回归 | `build/bridge-template-release-crt`：断言不含 `VCRUNTIME140D.dll`/`ucrtbased.dll`，含 `VCRUNTIME140.dll` |

## 证据

| 项 | 结果 |
|---|---|
| 旧 Template | 导入 `VCRUNTIME140D.dll`、`ucrtbased.dll` |
| 新 Template | 仅导入 `VCRUNTIME140.dll` |
| DLL 大小 | 70,656 字节（原 75,264） |
| `build` 组 | 12/12 |

## 工具链说明

本机的 VS 是 **18 Insiders**（`C:\Program Files\Microsoft Visual Studio\18\Insiders`，MSVC 14.52），`vswhere -products *` 默认不报预览版，因此先前误判为「没有 C++ 工具集」。

## 剩余风险

- 只有本机 Insiders 工具集可用；若需要固定到正式版 MSVC，需重编。
- 本机 `Run.cs` 仍优先 `.build\Debug`（gitignore），因此本机 JIT 会继续用调试桥；干净机器走 Template 的 Release 桥。

## JIT 客户端验证（2026-12-06）

把 `.build\Debug` 暂时移开，强制使用 Template 的 Release 桥，经 YDWEConfig 窗口化启动：

```text
ECSInit OK
War3Init OK
players=16
handle ref: 1 -> 2 -> 1
ticks=100..400
```

Release 桥可正常加载并驱动载荷。观察到一个独立现象：进程在约 5 秒后自行退出（无 .NET 崩溃事件），与桥无关，另行跟踪。
