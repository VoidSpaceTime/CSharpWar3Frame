# 总结：record-skipped-verification-items

## 结论

按用户 2026-12-28 指示，将“真实 WAN 延迟/丢包/长时间锁步验证”和“手动拖拽窗口边框 resize”两项从待办改为用户确认跳过/接受限制，README 与生产就绪计划已同步。

## 改动

| 文件 | 改动 |
|---|---|
| `README.md` | 已知限制与验证清单标注两项用户确认跳过（2026-12-28） |
| `.opencode/plan/production-readiness.md` | P3.2 标注手动 resize 用户确认跳过 |

## 验证

- 仅文档修改，无代码/构建/测试行为变更。
- `openspec validate record-skipped-verification-items --strict` 通过。
