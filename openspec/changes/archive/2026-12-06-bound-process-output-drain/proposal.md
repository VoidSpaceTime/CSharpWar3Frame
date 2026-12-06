# 提案：输出排空改为有界等待

- 状态：用户 2026-12-06 批准加固；等级 `full`，复盘 `R2`（进程生命周期、输出完整性）

## Why

`ProcessRunner` 在进程退出或超时后，用 `Task.WhenAll` 无限期等待 stdout/stderr 读取。若启动器拉起的客户端继承了管道写端并持续存活，读任务不会结束，CLI 会在游戏已启动的情况下挂住不返回。现有真实运行未复现，但代码没有上界。

## What Changes

- 读取使用独立的可取消令牌；进程结束或超时后最多再等 2 秒，超时则保留已读到的尾部诊断并继续返回结果。
- 成功路径仍返回真实退出码，超时路径仍标记 `Canceled`；不改变清理范围、退出码判定与启动探测。
- 新增直接回归：永不完成的读取任务必须在宽限期内返回“有界等待失败”；已完成任务正常返回。

## Impact

| 区域 | 影响 |
|---|---|
| `FrameBuild/` | `ProcessRunner` 的等待上界，请求/清理语义不变。 |
| `CSharpWar3Frame/` | 启动、退出码与日志行为不变，仅避免挂起。 |
| `War3Frame/`、`War3Frame.Generator/`、`Projects/` | 运行时、生成器与示例不变；`Regression` 增加一项用例。 |

验收：Debug/Release 构建 0 error；`build` 组与 `integration` 通过；不启动 War3 或 WE。
