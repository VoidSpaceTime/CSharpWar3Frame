# 任务：bound-process-output-drain

- [x] 用户于 2026-12-06 批准加固。
- [x] 回归：永不完成的读取任务在宽限期内返回，已完成任务正常返回。
- [x] 读取使用独立可取消令牌，进程结束或超时后最多再等 2 秒。
- [x] Debug/Release 构建、`build` 组（20/20）与 Release `integration`（5/5）通过；未启动客户端。
- [x] 严格校验并写总结；正式归档以 `openspec archive` 结果为准。
