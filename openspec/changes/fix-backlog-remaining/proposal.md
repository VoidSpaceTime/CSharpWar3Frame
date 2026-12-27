# 提案：处理 backlog 剩余可执行项（施法者规则与 fastcall tiering 覆盖）

## 元信息

- **Change ID**：`fix-backlog-remaining`
- **提案等级**：`light`
- **复盘强度**：`R1 Focused`（技术正确性 + 回归边界）
- **状态**：待审核
- **创建**：2026-12-28
- **来源**：`production-readiness` P0.3（backlog 剩余项逐项裁决）

## Why

backlog 剩余项中两项可直接修复且有明确缺陷：

1. **`GroupHelper.ApplyFilter` 施法者包含规则随参数变化**：当 `filter == None && customFilterId == null && maxTargets <= 0` 时快速路径直接返回原始列表，包含施法者；一旦传入自定义筛选、预设筛选或 `maxTargets`，施法者会被排除（除非 `TargetFilter.Self`）。同一查询仅因参数组合不同而返回不同施法者语义。
2. **fastcall 回归只覆盖默认分层编译**：`HandleRefFastcallRegression` 启动的 x86 子进程没有设置 `DOTNET_TieredCompilation=0`，只覆盖 Tier-0 路径（backlog fastcall 复核 #6）。

## What Changes

1. **`GroupHelper` 施法者规则统一**
   - 删除 `ApplyFilter` 的快速返回路径；所有范围/线形/扇形/最近查询统一执行同一压缩循环：目标等于施法者时仅当 `filter` 含 `TargetFilter.Self` 才保留，否则排除。
   - 保留 `TargetFilter.Self` 仍可命中施法者本人；自定义筛选与 `maxTargets` 不改变该规则。
   - 更新 `DomainRegression.SpatialSearch` 的预期（默认查询不含施法者，新增 `TargetFilter.Self` 断言）并新增一条回归覆盖默认/自定义筛选/Self 的一致性。
2. **fastcall 非分层编译覆盖**
   - `FrameBuild/Execution/ProcessRunner.cs`：`ProcessRequest` 新增可选 `Environment` 字典，`ProcessRunner` 启动子进程时写入 `StartInfo.Environment`。
   - `HandleRefFastcallRegression`：新增 `handle-ref-fastcall-x86-notiered`，以 `DOTNET_TieredCompilation=0` 启动 x86 子进程；既有 `handle-ref-fastcall-x86` 保持默认分层编译覆盖。
3. **其余 backlog 项裁决（本变更不修改代码）**
   - `Item.stackCount` / `maxStack` 等作者字段：保留为物品规格元数据，当前玩法未消费；不删除公共字段，后续需要堆叠玩法时另立变更。
   - `TimedSystemRoot` 的 `new` 隐藏基类方法：Friflo `SystemRoot` 对应方法非虚，保留现状并要求以 `TimedSystemRoot` 类型引用访问；不做破坏性封装。
   - 尸体 `TimerTask` 单槽：当前仅 `CorpseCleanup`/`RebornWait` 两个写入点且生命周期顺序串行，保留现状，记为结构性低风险。

## Non-Goals

- 不实现物品堆叠玩法，不改 `ItemBase` 字段或序列化。
- 不改 `SystemRoot` 继承结构或 Friflo API。
- 不改尸体计时策略、单位池/复活语义。
- 不改 `ProcessRunner` 现有清理、超时与输出排空行为。

## Capabilities

### Modified Capabilities

- `target-selection`：新增范围查询施法者包含规则一致性要求（默认/自定义/预设筛选下统一排除施法者，除非 `TargetFilter.Self`）。
- `reliable-build`：补充 `ProcessRequest` 环境变量传递与 fastcall 非分层编译回归覆盖。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `Src/Helpers/GroupHelper.cs` |
| `FrameBuild/` | `Execution/ProcessRunner.cs`（`ProcessRequest` 可选环境变量） |
| `Projects/Regression/` | `DomainRegression` 预期更新、新增施法者规则回归、`HandleRefFastcallRegression` 新用例 |
| `War3Frame.Generator/`、`CSharpWar3Frame/` | 不受影响 |
| `Vendor/`、模型/资源 | 不受影响 |

## 验收标准

1. `GroupHelper` 各范围查询在默认、自定义筛选、`maxTargets`、`TargetFilter.Self` 下施法者规则一致；相关回归通过。
2. `ProcessRequest` 可传递环境变量，`ProcessRunner` 子进程实际收到；`handle-ref-fastcall-x86` 与 `handle-ref-fastcall-x86-notiered` 通过。
3. Debug/Release 全量回归不下降（基线 258/258）；`openspec validate fix-backlog-remaining --strict` 与 `--all --strict` 通过。

## 风险与回滚

- **行为变化**：默认 `FindInCircle(caster, ...)` 不再返回施法者本人；现有代码若依赖默认返回自身需显式加 `TargetFilter.Self`。已检索框架内调用点：除测试外均传预设筛选或自定义筛选，无默认依赖。
- `ProcessRequest` 新增可选参数保持既有构造调用兼容（默认 null）。
- 回滚：恢复 `ApplyFilter` 快速路径与 `ProcessRequest` 原签名，删除新增回归。
