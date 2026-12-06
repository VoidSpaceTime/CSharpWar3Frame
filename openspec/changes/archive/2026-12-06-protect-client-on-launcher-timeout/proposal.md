# 提案：启动器超时不终止已启动的客户端

- 状态：2026-12-06 已获批准、实施并通过验证
- 等级：`full`；复盘：`R2 Targeted`（进程清理范围与启动判定）
- 对应 `framework-design-decisions/backlog.md` 的启动器超时 P2

## Why

`run` / `multi` 经 YDWEConfig 启动时复用构建工具的进程树清理。启动器如果已经拉起游戏但没有及时退出，超时会把启动器和游戏一起结束，然后才尝试验证客户端进程。

用隔离替身复用当前 `ProcessRunner` 实测：在 2 秒超时前，模拟客户端已写出就绪标记；清理后客户端已退出。只结束启动器的对照中，客户端仍存活，执行器约 2 秒返回。未用真实 War3 复现启动器卡住。

## What Changes

- 给受控子进程请求增加清理范围：默认仍清理进程树，只有 `YDWEConfig -launchwar3` 请求选择仅清理启动器自身。
- 不改变 30 秒超时、客户端进程探测、已有退出码规则、命令参数或直接启动路径。正常构建、打包、解包等工具继续使用原清理规则。
- 增加真实替身进程回归，覆盖超时后启动器结束、客户端存活、默认清理仍结束整棵树，并验证 CLI 启动路径选择正确策略。不启动真实 War3 或 WE。

## Impact

| 区域 | 影响 |
|---|---|
| `FrameBuild/` | `ProcessRequest`、`ProcessRunner` 与 YDWEConfig 启动分支；终止边界限于本次启动器。 |
| `CSharpWar3Frame/` | CLI 命令、配置和退出码规则不变；已启动客户端不会被启动器超时清理顺带结束。 |
| `War3Frame/` | 不改游戏内运行时、互操作与玩法。 |
| `War3Frame.Generator/` | 不改生成器或生成输出。 |
| `Projects/` | `Regression` 增加替身用例，demo/test 不改。 |

## Capabilities

- Modified Capabilities：`reliable-build` 增加启动器进程与客户端的清理边界。
