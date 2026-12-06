# 任务：protect-client-on-launcher-timeout

- [x] 用隔离替身确认当前超时清理会结束已就绪的子进程；仅清理启动器的对照保留子进程且等待按时退出。
- [x] 用户于 2026-12-06 批准。
- [x] 新增进程生命周期与启动编排回归；旧策略只失败于「启动器超时后模拟客户端存活」。
- [x] 实现按请求选择清理范围，仅 YDWEConfig 改用单进程清理。
- [x] Debug/Release 构建及 `build` 回归通过，Release `integration` 通过；R2 双视角已汇总，未启动 War3 或 WE。
- [x] 严格校验并写总结；正式归档以 `openspec archive` 结果为准。
