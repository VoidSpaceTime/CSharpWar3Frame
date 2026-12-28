# 总结：add-performance-baseline

## 结论

新增 SDK 性能基线入口 `dotnet Projects/Regression/bin/Release/net10.0/War3Frame.Regression.dll perf`，固定规模下输出 5 组指标（平均/最小/最大耗时与每次操作分配量），不设阈值、不进入默认回归。

## 改动

| 文件 | 改动 |
|---|---|
| `Projects/Regression/PerformanceBaseline.cs`（新增） | `perf` 入口：`attr-calc`、`buff-duration`、`spatial-grid-rebuild`、`spatial-circle-query`、`ui-layout`；预热 1 次后迭代 20 次，采样 `Stopwatch` 与 `GC.GetTotalAllocatedBytes` |
| `Projects/Regression/Program.cs` | `args == ["perf"]` 时直接运行基线与退出 |

## 基线数字（Release，2026-12-28，本机）

| 场景 | 规模 | avg_ms | min_ms | max_ms | alloc_kb_per_op |
|---|---|---:|---:|---:|---:|
| attr-calc | 2000 单位 / 6000 属性 | 2.414 | 2.171 | 3.645 | 256.8 |
| buff-duration | 1000 Buff | 0.199 | 0.054 | 2.809 | 0.0 |
| spatial-grid-rebuild | 2000 单位 | 0.176 | 0.057 | 2.311 | 0.0 |
| spatial-circle-query | 2000 单位 / 200 次查询 | 10.000 | 7.591 | 11.971 | 6388.9 |
| ui-layout | 1001 控件根+按钮 | 0.531 | 0.261 | 2.673 | 23.7 |

## 验证

- `dotnet build Projects/Regression/Regression.csproj -c Release` 通过；`perf` 退出 0 并输出 5 行 `PERF`
- 默认全量回归：Debug 261/261、Release 261/261（`perf` 不进入默认测试）
- `openspec validate add-performance-baseline --strict` 通过（`skip_specs: true`）

## 观察与剩余风险

- `spatial-circle-query` 每次操作 200 次查询合计分配约 6.4MB（约 32KB/查询），来自每次查询新分配结果列表与内部格子枚举；属于已知设计（查询可重入要求独立列表），若目标地图高频范围查询可评估缓冲池/结构复用。
- `attr-calc` 每次操作约 257KB 分配，主要是每次标脏/查询临时集合；仍需关注后续规模扩大。
- 基线数字受机器与后台负载影响，只适合同机前后对比；未包含原生渲染/同步网络耗时。
- 本变更尚未提交归档（用户休息期间预备实施，待确认）。
