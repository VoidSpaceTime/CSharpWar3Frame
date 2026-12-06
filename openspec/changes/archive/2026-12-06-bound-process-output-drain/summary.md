# 总结：输出排空有界

`ProcessRunner` 的 stdout/stderr 读取改用独立可取消令牌；进程退出或等待超时后最多再等 2 秒，超时即停止读取并以已获得的尾部诊断返回。退出码、`Canceled` 标记、清理范围和启动探测均未改变。

## 验证与 R2 复核

| 视角 | 证据 | 结论 |
|---|---|---|
| 挂起边界 | 新增 `build/output-drain-is-bounded` 直接传入永不完成的读取任务：宽限期后返回 `false` 并取消读取，实测耗时远小于兜底断言；已完成任务返回 `true` 且不误取消。 | 通过 |
| 既有进程语义 | `tool-timeout-cleans-process-tree` 与 `launcher-timeout-keeps-started-client` 继续保持通过，说明清理范围与保活行为未变。 | 通过 |

- `dotnet build Projects/Regression/Regression.csproj -c Debug` / `-c Release`：均退出 `0`。
- `dotnet Projects/Regression/bin/<配置>/net10.0/War3Frame.Regression.dll build`：Debug、Release 各 **20/20**。
- Release `integration`：**5/5**。

未启动 War3 或 WE。未验证真实启动器场景下的管道继承；本次改动的意义是不再依赖该前提。
