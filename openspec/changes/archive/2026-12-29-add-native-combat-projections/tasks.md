## 1. 实施

- [x] 1.1 眩晕附着特效：接入现有特效实体/`EffectNativeSystem`，配置缺失安全降级
- [x] 1.2 Root 移速投影：`UnitNativeSystem` 扩展 MoveSpeed/基线恢复与 snapshot
- [x] 1.3 闪电链 ECS 链式结算抽取 + `LightningVisualRequest`/`LightningNativeSystem` 句柄配对
- [x] 1.4 变形 `UnitFormState` + `UnitFormNativeSystem`（`DzSetUnitModel`，显式恢复模型）
- [x] 1.5 缴械 NoAttack 映射回归验证与缺口修复
- [x] 1.6 能力型状态属性（`Invisible`/`DetectRange`/`SightBonus`/`Freeze`）+ `UnitAbilityProjectionNativeSystem`（隐身 `W3FI`、无敌 `Avul`、显隐 `W3C*`、视野 `W3A*/W3B*`、冻结时间缩放/着色）
- [x] 1.7 `Projects/demo`、`Projects/test` 的 `w3x/table/ability.ini` 能力对象数据（`Apiv`/`Adts`/`AIsi` 派生）

## 2. 验证

- [x] 2.1 新增原生投影回归（SDK 桩/内存 Store，覆盖句柄、状态、清理、降级、能力开关序列与 ability.ini 一致性）
- [x] 2.2 SDK Debug/Release 全量回归通过
- [x] 2.3 `openspec validate add-native-combat-projections --strict`，写 `summary.md`
- [x] 2.4 按 `full/R2` 复核并修复，复跑回归
- [ ] 2.5 归档提交（用户确认后）
