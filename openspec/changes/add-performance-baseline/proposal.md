# 提案：SDK 性能基线测量入口

## 元信息

- **Change ID**：`add-performance-baseline`
- **提案等级**：`fast`（仅新增回归宿主的 `perf` 测量入口，无框架行为变更）
- **状态**：实施中
- **创建**：2026-12-28
- **来源**：`production-readiness` P3.4

## Why

缺少可重复执行的性能基线：需要知道目标规模下（大量单位/属性、Buff、空间索引与范围查询、UI 布局）每轮更新的耗时与分配量，为后续优化和正式地图容量评估提供数字依据。

## What Changes

1. `Projects/Regression/PerformanceBaseline.cs`（新增）：提供 `dotnet War3Frame.Regression.dll perf` 入口，固定规模、预热后迭代 20 次，输出 `PERF <场景> avg_ms/min_ms/max_ms alloc_kb_per_op`：
   - `attr-calc`：2000 单位 × 3 个属性（6000 属性实体）全部标脏后 `AttrCalculationSystem` 更新
   - `buff-duration`：1000 个持续 Buff 下 `DurationSystem + BuffDurationSystem` 更新
   - `spatial-grid-rebuild`：2000 个单位位置重建 `SpatialGridSystem`
   - `spatial-circle-query`：2000 单位网格上 200 次 `GroupHelper.FindInCircle`
   - `ui-layout`：1001 个控件（根 + 1000 按钮）整树标脏布局解析
2. `Projects/Regression/Program.cs`：`perf` 参数直接运行基线并退出，不混入默认回归列表。
3. 记录一次 Release 基线数据到总结，供后续对比。

## Non-Goals

- 不设性能通过/失败阈值；不改变任何运行时系统逻辑。
- 不做客户端渲染/原生同步性能测量（本入口是纯 ECS/SDK 微基准）。
- 不纳入 CI 默认运行（单独命令调用）。

## Impact

| 区域 | 影响 |
|---|---|
| `Projects/Regression/` | 新增 `PerformanceBaseline.cs`，`Program.cs` 增加 `perf` 分支 |
| `War3Frame/`、`FrameBuild/`、`CSharpWar3Frame/`、`Projects/test/` | 不受影响 |
| `Vendor/`、模型/资源 | 不受影响 |

## 验收标准

1. `dotnet build Projects/Regression/Regression.csproj -c Release` 通过；`dotnet Projects/Regression/bin/Release/net10.0/War3Frame.Regression.dll perf` 退出 0 并输出 5 行 `PERF` 指标。
2. 默认全量回归不包含 perf 场景且通过（基线 261/261）。
3. `openspec validate add-performance-baseline --strict` 通过。

## 风险与回滚

- 基线数字受机器负载影响，只作为同一环境下的相对对比；记录命令与规模。
- 回滚：删除 `PerformanceBaseline.cs` 与 `Program.cs` 的 `perf` 分支。
