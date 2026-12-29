## 1. 实施

- [x] 1.1 新增 `AbilityPreset` 技能预设（单体/区域/弹道/治疗/控制/DoT/自身 Buff/引导/被动属性）
- [x] 1.2 新增 `AttackPreset` 攻击预设（近战/远程/闪电链，写入现有属性与组件）
- [x] 1.3 新增参数校验与 XML 注释，保持返回 `AbilitySpecBuilder` 可继续链式扩展
- [x] 1.4 `README.md` 补充预设库使用要点

## 2. 验证

- [x] 2.1 新增 `AbilityPresetRegression` 覆盖每个预设生成结果、非法参数拒绝与代表性端到端执行
- [x] 2.2 SDK Debug/Release 全量回归通过（288/288）
- [x] 2.3 `openspec validate add-ability-preset-library --strict`，写 `summary.md`
- [x] 2.4 按 R1/R2 复核并修复问题，复跑回归（reviewer 最终 verdict：approve）
- [x] 2.5 归档提交（用户确认后）
