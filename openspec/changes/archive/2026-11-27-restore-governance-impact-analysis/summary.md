# 实施总结：restore-governance-impact-analysis

- **等级 / 复盘强度**：`light` / `R1 Focused`（治理文档一致性）
- **批准**：2026-11-27 用户批准本治理整改规划第 3 项

## 改动

在 `openspec/specs/repository-governance/spec.md` 增补一条 requirement `多项目全局影响分析`，覆盖 `War3Frame/`、`War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/`、`Projects/` 五个区域，要求受影响区域给出改动点、不受影响区域给出原因，并记录在 `proposal.md` 的 Impact 段。

无代码改动，`AGENTS.md` 文本与新 requirement 一致，未修改。

## 取证依据

| 项 | 结果 |
|---|---|
| 缺失确认 | `grep 影响分析 openspec/specs/repository-governance/spec.md` 归档前 0 命中 |
| 来源追溯 | `2026-08-13-establish-openspec-governance` 的 `ADDED Requirements / Architect-level global impact analysis` |
| 丢失原因 | `2026-09-12-adopt-official-openspec-workflow` 重建 `repository-governance` 时以 9 条 requirement 覆盖式写入，未并入该条 |
| 背离对象 | `specs/repository-governance/spec.md:9`「`openspec/specs/` 是当前系统行为的唯一真相入口」而 `AGENTS.md:59` 仍在强制该规则 |

## 验证

| 项 | 结果 |
|---|---|
| `openspec validate restore-governance-impact-analysis --strict` | valid |
| 归档后基线 grep `多项目全局影响分析` | 命中 |
| 归档后基线 grep 五个区域名 | 全部命中 |
| `openspec validate --all --strict` | 22 passed, 0 failed |

### R1 视角：技术准确性

delta 的 requirement 名与基线既有 9 条无冲突（基线无同名 requirement）；`ADDED` 段只含一条 requirement，且两个 scenario 覆盖「局部改动」与「跨区域改动」两种提案形态，符合 `repository-governance:16`「delta 只含 ADDED/MODIFIED/REMOVED/RENAMED 且不得跨段冲突」。verdict：通过。

## 剩余风险

- `2026-09-12-adopt-official-openspec-workflow` 的覆盖式重建可能还有其它未发现的语义遗漏。本次只处理已取证的这一条；如需全量回归，须另开 change 逐条比对 129 个归档的 `ADDED` 与基线。
- 该 requirement 无自动化校验，`openspec validate` 只检查结构，不检查 `proposal.md` 是否真的逐区域写了影响分析。
