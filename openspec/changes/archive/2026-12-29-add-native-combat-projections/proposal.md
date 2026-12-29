# 提案：原生战斗效果投影（控制表现、移速、闪电链、变形、能力型状态）

## 元信息

- **Change ID**：`add-native-combat-projections`
- **提案等级**：`full`（新增 ECS 组件/请求 + Native 执行/投影 + 设计说明 + 回归）
- **状态**：已批准，实施完成待复核/归档
- **创建**：2026-12-29
- **来源**：`add-ability-preset-library` 的原生依赖拆分；用户确认需支持眩晕原生暂停+特效、定身移速 0、闪电链原生闪电、变形模型+沉默+减速、缴械禁攻；追加用户要求：补充隐身、显隐/反隐光环、视野修改、无敌、冻结 5 个必须操作原生能力的效果（参考 xlik 实现）

## Why

`add-ability-preset-library` 不应直接调用 War3 原生 API；但地图常见的战斗效果需要原生投影：

- 眩晕：现有 `ControlStateTransitionSystem` 已把 `Stun/CrackFly` 合成为 `Pause` 并调用 `PauseUnit`，缺眩晕附着特效。
- 定身：现有 `Root` 映射只关闭寻路（`SetUnitPathing(false)`），需要同时投影 `MoveSpeed = 0` 并在解除后恢复。
- 闪电链：游戏真相是 ECS 选敌/跳数/衰减/伤害；原生需要 `AddLightningEx` 连线表现与句柄配对。
- 变形：现有 Buff/控制可覆盖沉默与减速，缺“模型覆盖并恢复”的原生投影。
- 缴械：现有 `NoAttack` 控制已通过 `UnitControlNativeSystem` 调用 `DzUnitDisableAttack`，只需在预设层暴露，不需要新原生能力。

本变更补齐这些原生投影，保持在现有 Native 分层内：ECS 是真相，Native 系统消费请求/状态并配对句柄；Helper/预设不直接调用原生 API。

## 复用还是重构（现状检查结论）

| 现有实现 | 处理 | 原因 |
|---|---|---|
| `ControlStateTransitionSystem` + `ControlStateNativeRequest` + `UnitControlNativeSystem` | **沿用并扩展** | 已正确承担 Stun→Pause、Root→Pathing、NoAttack→`DzUnitDisableAttack`、Silence→`ACsp`、Hide→`ShowUnit`；有状态快照/事件/请求完整链路 |
| `YDApi.YDWEUnitAddStun` / `YDApi.EXPauseUnit` | **不沿用为运行时入口**（保留 API 包装不动） | 只是 `EXPauseUnit` 的裸 JAPI 包装，绕过 ECS 控制真相/免疫/多来源叠加；标准 `JassApi.PauseUnit` 已由 `UnitControlNativeSystem` 使用 |
| `EffectHelper` / `EffectNativeSystem`（`AddSpecialEffectTarget` + `HandleAdd/HandleRemove`） | **沿用** | 眩晕附着特效复用现有 ECS 特效实体与句柄配对，不另建一套特效句柄管理 |
| `UnitNativeSystem` compare-sync（Health/Mana） | **沿用并扩展** | 定身移速投影走同一 compare-sync 机制，新增 MoveSpeed 投影与基线 |
| `AttackSimulationSystem.ResolveChain` | **沿用/抽象共享** | 攻击链伤害仍走现有 ECS 链式选敌；技能闪电链复用共享链式选敌逻辑并生成原生连线请求 |
| 闪电连线、变形模型覆盖 | **新增** | 仓库目前只有 `JassApi.AddLightningEx`/`DzApi.DzSetUnitModel` 裸 API，无 ECS 请求/生命周期投影 |

## What Changes

### 1. 眩晕原生表现（沿用 Pause 合成）

- 保持 `Stun/CrackFly` 由 `ControlStateTransitionSystem` 合成 `Pause` → `UnitControlNativeSystem` 调用 `JassApi.PauseUnit`。
- 新增可选的控制表现配置（如 `ControlPresentationRegistry` / 等价静态配置）：为 `ControlType.Stun` 配置附着特效模型与挂点（不内置固定资源路径，未配置则不创建特效）。
- Stun 进入有效状态时创建 ECS `EffectBase` 附着特效实体（复用现有 `EffectHelper`/`EffectNativeSystem`，`EffectAttachment` 指向单位），在 Stun 离开、单位销毁清理时发出 `EffectDestroyRequest`；不新增特效句柄管理重复实现。
- 多来源眩晕合并由现有控制属性叠加负责，只在 0↔正跳变时创建/销毁一次。

### 2. 定身移速投影（沿用 Root 映射并扩展）

- `Root`/`CrackFly` 等 immobilize 控制继续由现有 `ControlStateNativeRequest` 处理寻路/暂停。
- `UnitNativeSystem` 增加 MoveSpeed 的 compare-sync 投影：
  - 有效 `Root`/`CrackFly`（`ControlHelper.IsImmobilized`）时目标原生移速为 `0`；
  - 否则使用 ECS `MoveSpeed` 属性最终值；若单位没有该属性，首次 Native 同步时用 `JassApi.GetUnitDefaultMoveSpeed` 捕获基线并保存到单位状态，解除定身后恢复该基线；
  - 与现有 Health/Mana 投影共用容差与快照机制，避免每帧重复设置。
- `NoAttack`/`Silence` 的现有原生映射保持不变。

### 3. 闪电链 ECS 结算与原生连线

- 抽取/复用链式选敌与衰减辅助（从 `AttackSimulationSystem.ResolveChain` 提取共享逻辑），供攻击链与技能链共用；伤害仍走 `DamageRequest`/ECS 扣除。
- 新增 ECS 链式效果定义/步骤（或等价的链式请求组件）与结算系统：按主目标→范围内最近未命中敌对单位跳数、按衰减计算每跳伤害，生成逐跳 `LightningVisualRequest`（起止实体/坐标、四字码/模型、颜色、持续时间）。
- 新增 `LightningNativeSystem`（Native 层）：
  - 消费请求创建 `AddLightningEx`，相邻完成 `HandleHelper.HandleAdd`；
  - 记录原生 `JLightning` 句柄与到期时间，到期/取消/单位销毁清理时 `HandleHelper.HandleRemove` 后 `DestroyLightning`；
  - 同一单位/请求的句柄只在唯一 Native 系统创建与销毁；
  - 闪电代码/颜色/持续时间由预设或配置传入，不内置固定资源。
- 攻击链 `AttackSimulationSystem` 在每跳生成相同 `LightningVisualRequest`（若无配置可不生成视觉，仅保留伤害）。

### 4. 变形模型覆盖（新增 ECS 状态 + Native 投影）

- 新增 ECS `UnitFormState`（或等价组件）：记录目标模型、恢复模型、来源实体、优先级/激活状态；变形同时通过现有 `Silence` 属性与 `MoveSpeed` 修正 Buff 施加沉默/减速，不新增控制类型。
- 新增 `UnitFormNativeSystem` 投影：按 ECS 状态调用 `DzSetUnitModel` 切换模型；来源移除/到期/单位销毁时恢复 `restoreModel`；覆盖写入按优先级/最新来源语义收敛（同一单位只保留一个主动模型覆盖）。
- 由于 1.27 原生无可靠 `GetUnitModel`，预设/模板必须显式提供 `polymorphModel` 与 `restoreModel`（或单位创建时作者登记的基础模型）；缺失时拒绝该效果而不是猜资源路径。
- `DzSetUnitModel` 非句柄 API，不走 HandleAdd/Remove；但需要保证只在 Native 层调用，ECS/Helper 不直接调用。

### 5. 缴械

- 复用现有 `AttributeHelper.NoAttack` → `ControlType.NoAttack` → `UnitControlNativeSystem` 的 `DzUnitDisableAttack` 投影；补充“解除后恢复攻击”“多次缴械来源叠加/免疫压制”“单位销毁清理”回归，确认现有路径无缺口，不新增原生 API。

### 6. 能力型状态投影（隐身 / 显隐光环 / 视野修改 / 无敌 / 冻结）

参考 xlik `ability/invisible.lua`、`visible.lua`、`sight.lua`、`invulnerable.lua`、`freeze.lua` 与 `common/superposition.lua` 的原生实现方式，新增 ECS 状态属性与单一 Native 投影系统：

- ECS 状态属性（`AttributeHelper`，可由现有 `ModifyHelper`/Buff 叠加）：`Invisible`（>0 隐身）、`DetectRange`（显隐/反隐侦测半径，0 表示无）、`SightBonus`（昼夜视野加成，可正可负）、`Freeze`（>0 冻结）；无敌沿用既有 `AttributeHelper.Invulnerable`。
- 新增 `UnitAbilityProjectionNativeSystem`（order 49，属性重算与控制跳变之后）做 compare-sync：
  - `Invisible` → 增删自定义 `Apiv` 派生能力 `W3FI`；
  - `Invulnerable` → 增删标准原版 `Avul`（与 xlik 一致）；只移除投影自己添加的实例，单位模板自带 `Avul` 保留；
  - `DetectRange` → `<50` 视为无侦测（0），`>=50` 按 `Floor(v/100+0.5)` 取整到 100 档并封顶 2000，增删对应 `Adts` 派生能力 `W3C0..W3CJ`；
  - `SightBonus` → 按 1..5000 梯度（`AIsi` 派生 `W3A*/W3B*`）分解，每档能力最多开关一次，`AwayFromZero` 四舍五入（±0.5→±1）并限制 ±16665，按位图差量同步；
  - 增删失败不推进状态并下一帧重试（`Avul` 仅添加成功后记投影所有），每秒核对目标仍生效的已应用能力并补回，状态绑定句柄、换绑重新对账；
  - `Freeze` → `SetUnitTimeScale(unit, 0)`（解除恢复 `1`），可选 `UnitFreezeTint` 组件在该次投影写入 `SetUnitVertexColor`（解除恢复白色 `255,255,255,255`）；并作为 Pause 合成源之一进入 `ControlStateTransitionSystem`，与眩晕一样暂停单位（不可移动/行动）。
- 自定义能力对象数据（`W3FI`、`W3A*`/`W3B*`、`W3C*`）放入项目 `w3x/table/ability.ini`，随现有 w3x2lni `obj` 打包注入；`Projects/demo` 与 `Projects/test` 内置该文件（`new` 命令从 demo 复制，后续项目自带）。`Avul` 使用原版标准能力，不依赖注入。
- 这些效果不新增 `ControlType` 路径：既有 `ControlType.Invulnerable`/`ControlType.Invisible` 仍只走控制事件广播、`UnitControlNativeSystem` 仍不写原生；新投影只读状态属性，避免与 `ControlStateNativeRequest` 的双真相。

## Non-Goals

- 不引入新控制类型替代现有属性（眩晕/定身/沉默/缴械仍以现有控制属性为真相）。
- 不直接使用 `YDApi.YDWEUnitAddStun`/`EXPauseUnit` 作为业务入口；不改 `War3Frame/Library/Api` 裸 API 包装。
- 不实现复杂变形技能树/模型缩放/贴图覆盖/动画替换（本次仅模型路径覆盖 + 沉默 + 减速）。
- 不实现闪电链弹射物理弹道/追踪表现（仅原生`AddLightningEx`连线与 ECS 伤害跳转）。
- 不新增资源文件或默认模型路径；不要求真实 War3 客户端验证作为阻塞项，客户端验证另行征得用户同意。
- 能力型投影只做状态→原生能力/时间缩放/着色开关，不实现 Buff 时长、叠加计数或图标/提示（由后续 `add-ability-preset-library` 及地图配置组合）；不改造 w3x2lni 打包管线（能力数据直接作为项目 `w3x/table/ability.ini` 输入）。
- 冻结不保留单位原有自定义时间缩放/顶点色（1.27 无对应读取 API），不附着额外模型（仅可选顶点色）；隐身不实现渐隐渐显时长控制。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 新增控制表现配置/组件、UnitForm 状态、Lightning 请求/原生系统、`UnitAbilityProjectionNativeSystem`、能力型状态属性（`Invisible`/`DetectRange`/`SightBonus`/`Freeze`）；扩展 `UnitNativeSystem`、`ControlStateTransitionSystem`、`AttackSimulationSystem`/共享链式逻辑；不改既有事件契约 |
| `War3Frame.Generator/` | 不影响：不新增模板/生成器特性 |
| `FrameBuild/` | 不影响：能力对象数据作为项目 `w3x/table/ability.ini` 走既有 table 同步与 `obj` 打包，无需修改构建代码 |
| `CSharpWar3Frame/` | 不影响 |
| `Projects/Regression/` | 新增原生投影请求/状态/句柄生命周期回归（SDK 可测部分），含能力型投影能力开关序列与 Avul 保护；现有回归保持通过 |
| `Projects/demo/`、`Projects/test/` | 新增 `w3x/table/ability.ini`（自定义能力对象数据 `W3FI`/`W3A*`/`W3B*`/`W3C*`） |
| `README.md` / 规格 | 新增投影行为、能力数据依赖与限制说明 |

## 验收标准

1. SDK Debug/Release 全量回归通过，覆盖：Stun 进入/多来源叠加/退出/单位销毁时特效实体生命周期与句柄配对；Root 期间移速投影 0、解除恢复基线与 ECS 值；闪电链逐跳伤害与 `LightningVisualRequest` 生成、Native 系统句柄创建/销毁配对（无原生环境安全跳过）；变形模型组件与恢复语义、来源清理；缴械开关恢复。
2. 业务/Helper/Preset 层零原生 API 调用；所有新原生调用位于 `Systems/Native/*`，HandleAdd/HandleRemove 成对且同系统单点。
3. 现有回归不回归；`openspec validate add-native-combat-projections --strict` 通过。
4. 文档明确原生 API 风险（`DzSetUnitModel`、`AddLightningEx`、`UnitAddAbility`/`UnitRemoveAbility`、`SetUnitTimeScale`、`SetUnitVertexColor`、`SetUnitPathing`）与需用户另行授权的客户端验证范围。
5. 回归覆盖：隐身/无敌/显隐侦测/视野加成/冻结的进入与解除调用序列、多来源叠加、单位模板自带 `Avul` 不被移除、显隐半径取整与档位映射、视野梯度分解每档只用一次、无 `UnitNative`/零句柄安全跳过；`ability.ini` 含全部被引用的能力 rawcode。

## 风险与回滚

- 原生 API 行为差异：`DzSetUnitModel`/`AddLightningEx` 需真实客户端确认；SDK 回归覆盖 ECS 请求/句柄生命周期，不覆盖视觉表现。回滚为移除新增投影组件/系统与调用点。
- 配置缺失：未配置眩晕特效/闪电样式/变形模型时安全降级（不创建视觉或拒绝该参数），不靠固定路径。
- 句柄泄漏风险：闪电/特效只由唯一 Native 系统创建与销毁；使用 HandleAdd/HandleRemove 相邻配对，拆出后作为回归重点。
- `MoveSpeed` 投影可能与地图自定义移速修改冲突：以 ECS `MoveSpeed` 与捕获基线为唯一真相，文档说明优先级。
- 能力型投影依赖项目 `w3x/table/ability.ini` 定义自定义能力 rawcode；旧项目缺失该文件时 `UnitAddAbility` 对未定义 rawcode 无效果且不报错（文档记录，可从 `Projects/demo` 复制）。`Avul` 是标准能力，无此依赖。
- `SetUnitTimeScale`/`SetUnitVertexColor` 无法读取原值：解除冻结按默认 `1`/白色恢复，可能覆盖地图对单位自定义的时间缩放/顶点色（文档记录）。`Adts`/`AIsi`/`Apiv` 派生能力在 1.27 的实际效果（显隐/反隐、视野增减、永久隐身）需真实客户端确认。
