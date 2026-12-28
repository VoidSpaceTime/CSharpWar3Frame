# 提案：记录用户确认跳过的验证项

## 元信息

- **Change ID**：`record-skipped-verification-items`
- **提案等级**：`fast`（仅文档记录，无行为变更）
- **状态**：实施中
- **创建**：2026-12-28
- **来源**：用户 2026-12-28 指示：真实 WAN 延迟/丢包暂不验证；手动拖窗口边框 resize 没必要并跳过

## Why

生产就绪清单中两项长期未验证项已由用户明确裁决跳过，需要把 README 与计划中的待办/限制状态改为“用户确认跳过”，避免继续作为未完成项。

## What Changes

1. `README.md`：将真实 WAN 延迟/丢包/长时间锁步与手动拖边框 resize 明确记录为用户确认跳过/接受限制，不再作为未完成待办。
2. `.opencode/plan/production-readiness.md`：同步 P3.2 的用户裁决说明。

## Non-Goals

- 不修改任何代码、构建或运行时行为。
- 不删除已知限制说明本身，仅标注裁决状态与日期。

## Impact

| 区域 | 影响 |
|---|---|
| `README.md`、`.opencode/plan/production-readiness.md` | 文档状态同步 |
| 代码/构建/测试 | 不受影响 |

## 验收标准

1. README 中两项均标注用户裁决跳过（2026-12-28）。
2. `openspec validate record-skipped-verification-items --strict` 通过。
