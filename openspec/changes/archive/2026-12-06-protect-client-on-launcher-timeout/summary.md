# 总结：启动器超时不终止已启动的客户端

`ProcessRequest` 默认仍清理进程树，只有 YDWEConfig 启动请求改为仅清理启动器。30 秒等待上限、PID 探测、原有退出码判定和直接启动路径保持不变；发布与打包不受影响。

## 验证与 R2 复核

| 视角 | 证据 | 结论 |
|---|---|---|
| 进程清理 | `build/tool-timeout-cleans-process-tree` 启动真实的工具替身及其子进程，并确认等待超时后两者退出。 | 通过 |
| 启动编排 | `build/launcher-timeout-keeps-started-client` 经过真实 `LaunchAdditionalAsync` 及 `ProcessRunner`；仅替换启动器程序并缩短测试超时。旧策略失败于 `timeout must not terminate the already started client`；修复后启动器已退出，客户端替身仍存活，实际 PID 探测确认启动。既有 `config-and-bounded-multi` 通过。 | 通过 |

- `dotnet build Projects/Regression/Regression.csproj -c Debug` / `-c Release`：均退出 `0`。
- `dotnet Projects/Regression/bin/<配置>/net10.0/War3Frame.Regression.dll build`：Debug、Release 各 **19/19**。
- 同一 Release 宿主 `integration`：**5/5**。

未启动真实 War3、WE 或 YDWEConfig。回归验证框架清理策略，不证明真实启动器会何时退出，也不判断客户端是否已完成地图加载。
