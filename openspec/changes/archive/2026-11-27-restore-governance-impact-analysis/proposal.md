# 提案：把全局影响分析要求写回 repository-governance 基线（restore-governance-impact-analysis）

## 元信息

- **Change ID**：`restore-governance-impact-analysis`
- **提案等级**：`light`（只补一条缺失契约，无代码改动）
- **复盘强度**：`R1 Focused`（治理文档一致性）
- **状态**：`已批准`（2026-11-27 用户批准本治理整改规划）
- **日期**：2026-11-27

## Why

`AGENTS.md:59` 仍以强制口吻要求「所有提案都要从架构师视角检查本仓库多项目结构」，覆盖 `War3Frame/`、`War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/`、`Projects/` 五个区域。

但真相层缺失该契约：

```
openspec/specs/repository-governance/spec.md  grep "影响分析" → 0 命中
```

追溯来源：该要求最初由已归档 change `2026-08-13-establish-openspec-governance` 以 `ADDED Requirements / Architect-level global impact analysis` 引入。后续 `2026-09-12-adopt-official-openspec-workflow` 重建 `repository-governance` 时，用 9 条新 requirement 覆盖式写入基线，未把这条并入，形成「规则只在 `AGENTS.md`、真相层无契约」的背离——恰好违反 `specs/repository-governance/spec.md:9`「`openspec/specs/` 是当前系统行为的唯一真相入口」。

具体后果：新提案缺少影响分析不会有任何门禁可查，只能靠人工读 `AGENTS.md`；`openspec validate` 也不覆盖这层。

## What Changes

在 `repository-governance` 增补一条 requirement，把 `AGENTS.md` 已有的要求固化为可校验的契约文本：

| 项 | 内容 |
|---|---|
| requirement 名 | `多项目全局影响分析` |
| 覆盖区域 | `War3Frame/`、`War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/`、`Projects/` |
| 约束 | 提案 SHALL 逐区域说明是否受影响；不受影响的区域 MUST 说明原因 |
| 落点 | `proposal.md` 的 `## Impact` 段 |

不改 `AGENTS.md`（其文本已一致），不改任何代码。

## Non-Goals

- 不引入自动化校验脚本（`openspec validate` 不支持自定义 requirement 语义检查）。
- 不重修 `2026-09-12-adopt-official-openspec-workflow` 的其它覆盖遗漏；本次只处理这一条已确认的实质缺口。
- 不改 `repository-governance` 现有 9 条 requirement。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 不受影响：无代码改动 |
| `War3Frame.Generator/` | 不受影响：无生成器契约改动 |
| `FrameBuild/` | 不受影响：构建编排不变 |
| `CSharpWar3Frame/` | 不受影响：CLI 行为不变 |
| `Projects/` | 不受影响：无测试或示例改动 |
| `openspec/` | 唯一改动区域：新增 delta 与一条基线 requirement |

## 验收标准

1. `openspec validate restore-governance-impact-analysis --strict` 通过。
2. 归档后 `openspec/specs/repository-governance/spec.md` 含 `多项目全局影响分析`，且能 grep 到五个区域名。
3. 归档后 `openspec validate --all --strict` 仍全绿。

## 风险与回滚

- 风险：极低。纯文档增补，不改变任何运行时或构建行为。
- 回滚：删除该 requirement 段即可；delta 与基线是文本，`git` 可精确还原。
