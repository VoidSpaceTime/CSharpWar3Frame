# 总结：fix-backlog-remaining

## 结论

backlog 剩余可执行项已处理：`GroupHelper` 范围查询统一施法者规则（仅 `TargetFilter.Self` 保留施法者，默认/自定义筛选一致排除），并补齐 fastcall 回归的非分层编译覆盖（`ProcessRequest` 环境变量传递 + `DOTNET_TieredCompilation=0` x86 子进程）。Debug/Release 全量回归 260/260。

## 改动

| 文件 | 改动 |
|---|---|
| `War3Frame/Src/Helpers/GroupHelper.cs` | 删除 `ApplyFilter` 无筛选/无限制快速返回路径；所有查询统一压缩循环，施法者仅在筛选含 `Self` 时保留 |
| `FrameBuild/Execution/ProcessRunner.cs` | `ProcessRequest` 新增可选 `Environment` 字典；`ProcessRunner` 启动子进程时写入 `StartInfo.Environment` |
| `Projects/Regression/DomainRegression.cs` | `SpatialSearch` 预期改为默认结果不含施法者，并断言 `TargetFilter.Self` 命中施法者 |
| `Projects/Regression/BacklogRuntimeRegression.cs` | 新增 `TARGET-caster-excluded-unless-self`：默认查询、自定义筛选、Self 三种组合一致性 |
| `Projects/Regression/HandleRefFastcallRegression.cs` | 新增 `handle-ref-fastcall-x86-notiered`（`DOTNET_TieredCompilation=0`）；子进程输出携带 `tiered=` 验证环境变量实际传入 |

## 本变更裁决为“不修改”的 backlog 项

- `Item.stackCount` / `maxStack` 等作者字段：保留为物品规格元数据，未接堆叠玩法，后续需要时另立变更。
- `TimedSystemRoot` 的 `new` 隐藏基类方法：Friflo `SystemRoot` 方法非虚，保留现状，要求以 `TimedSystemRoot` 类型引用访问。
- 尸体 `TimerTask` 单槽：当前 `CorpseCleanup` 与 `RebornWait` 生命周期串行，保持现状并记结构性低风险。
- `UIInput` 按键、`Item.isConsumable`、`TriggerSpecBuilder`、`TimerTask` owner、`UIComponent.Destroy`、模板重名等既有 P3 已在更早变更修复。

## 验证

- SDK：Debug 260/260、Release 260/260（新增 `TARGET-caster-excluded-unless-self` 与 `handle-ref-fastcall-x86-notiered`）
- `openspec validate fix-backlog-remaining --strict` 通过；`--all --strict` 21/21
- 未启动 War3；全部为 SDK/构建回归变更。

## 剩余风险

- 行为变化：默认 `GroupHelper.FindInCircle(caster, ...)` 不再返回施法者本人；需要包含自身须显式使用 `TargetFilter.Self`。已检索框架内调用点，除回归测试外均已传预设/自定义筛选，无默认依赖。
- `ProcessRequest.Environment` 只覆盖新增键，不改既有子进程环境变量清理行为；默认参数为 null 时行为与之前一致。
- 验证期间 build 组偶发一次失败（`build/pack-mode-is-obj`：`Release run succeeds`），重跑及随后 Debug/Release 全量 260/260 均通过；此前已记录为构建测试偶发波动，与本变更无关。
