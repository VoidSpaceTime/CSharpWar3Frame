# 提案：打包模式统一为 obj（unify-pack-mode-obj）

## 元信息

- **Change ID**：`unify-pack-mode-obj`
- **提案等级**：`light`
- **复盘强度**：`R0`
- **状态**：`待审核`
- **日期**：2026-12-03
- **目标一句话**：`run` 的所有构建模式统一用 `obj` 打包，取消 Release 的 `slk` 分支。

## Why

2026-12-03 四组对照实验（同一份 C# 载荷，只改打包模式）：

| 载荷 | 打包模式 | 结果 |
|---|---|---|
| JIT | `slk` | `JassApi.CreateUnit("hfoo")` 返回 0，`nativeUnits=0` |
| JIT | `obj` | 正常：`nativeUnits=2`、生命 840 |
| AOT | `slk` | `CreateUnit` 返回 0，`nativeUnits=0` |
| AOT | `obj` | 正常：生命 840、ticks > 1000 |

`Run.cs:202` 在 Release 固定使用 `slk`，而 Release 正是 AOT 生产路径。结果是 `run -r` 产出的地图在游戏里建不出单位，表现为「初始化正常但玩法全空」。此前误判为 AOT 运行时缺陷，实为打包模式。

`SyncW3xFile.cs` 解包回同步已使用 `obj`，本变更只消除 `Run.cs` 的不一致。

## What Changes

| 项 | 改动 |
|---|---|
| P1 | `Run.cs` 的 `CreatePackedMapAsync` 调用固定传 `"obj"`，删除 `Release ? "slk" : "obj"` 分支 |
| P2 | `build` 组新增 `pack-mode-is-obj`：Test/Build/Release 三种模式均断言打包参数为 `obj` |

## Non-Goals

- 不调查 `slk` 为何剔除对象数据（w2l 行为），也不修改 w3x2lni。
- 不改 `SyncW3xFile` 的解包回同步模式（已是 `obj`）。
- 不改变 callback 的 `ModuleName`/`IsNative` 切换逻辑。
- 不改变 AOT/JIT 发布参数。

## Impact

| 区域 | 影响 |
|---|---|
| `FrameBuild/` | 受影响：`Run.cs` 一处模式参数 |
| `CSharpWar3Frame/` | 无代码改动；`run -r` 产物内容变化（不再 SLK 优化） |
| `War3Frame/` | 不受影响：运行时不感知打包模式 |
| `War3Frame.Generator/` | 不受影响 |
| `Projects/` | `Regression` 新增 1 个 `build` 用例 |

## 验收标准

1. 先红：`pack-mode-is-obj` 在未修复代码上对 Release 失败（当前为 `slk`）。
2. 三种模式打包参数均为 `obj`，`build` 组 10/10。
3. `run -r` 产出的地图在客户端能创建单位（AOT+obj 已验证：生命 840、ticks > 1000）。
4. `dotnet build FrameBuild/War3FrameBuild.csproj` 0 error。

## 风险与回滚

- Release 产物不再做 SLK 优化，地图体积可能增大、加载略慢；换取运行期对象数据完整。
- 若后续查明 `slk` 可安全启用（例如显式保留对象数据），可再立变更恢复。
- 回滚：恢复 `Run.cs` 的三元表达式即可。

## 分级判定

- 影响范围：`FrameBuild/` 单点 + 一个回归用例。
- 风险等级：低（打包参数）。
- 可逆性：高。
- 是否跨项目：否。
- 是否改公共契约：`run` 产物内容变化，不改 CLI 参数。
