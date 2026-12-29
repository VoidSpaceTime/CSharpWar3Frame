# 总结：add-native-combat-projections

## 结论

在现有控制/原生投影链路上补齐了 10 类战斗效果（原 5 类 + 追加的隐身/显隐/视野/无敌/冻结），保持“ECS 是真相、Helper 不直接调用原生、Native 层唯一执行/配对句柄”的分层：

- 眩晕：沿用 `ControlStateTransitionSystem` 合成 `Pause` → `UnitControlNativeSystem` 调用 `PauseUnit`；新增可配置附着特效（`ControlPresentationRegistry` + `ControlVisualAttachment`），复用现有 `EffectBase`/`EffectNativeSystem` 句柄管理；多来源只在 0↔正跳变时操作一次，未配置/无有效原生目标时不创建特效、不回退原点特效。
- 定身：沿用 `Root/NoPath` 映射并修正进入/解除的 `SetUnitPathing` 开关方向；新增 order 47 的 `UnitMoveSpeedNativeSystem`（位于 AttrCalculation 45 与 ControlStateTransition 46 之后）做 MoveSpeed compare-sync：Root/眩晕/击飞期间投影移速 0，解除后恢复 ECS `MoveSpeed` 或首次捕获的 `GetUnitDefaultMoveSpeed` 基线；`AttributeHelper.GetOrCreateContributionAttr` 给首次贡献创建的 `MoveSpeed` 打 `AutoCreatedMoveSpeedAttrTag`（模板显式 `MoveSpeed=0` 走 `CreateAttr` 不打标保持 0），Buff/ModifyHelper/物品等首次贡献均由 Native 层用默认基线回填，避免百分比/固定贡献从 0 起算；Root 与首个移速贡献同轮生效时扫描顺序仍先投影 0，基线回填分支不拖延控制归零。
- 闪电链：抽取共享链式选敌/衰减逻辑（`ChainLightningHelper`），统一负衰减/NaN/非有限时长边界与逐跳有限值检查；新增 `ChainLightningEffectData`、`EffectStepKind.ChainLightning`、`EffectChainBuilder.ChainLightning`、`ChainLightningEffectSystem` 与 `LightningVisualRequest`/`LightningNativeSystem`；每跳生成 `DamageRequest` 与原生连线请求，Visual Native 唯一创建/销毁 `AddLightningEx` 并配对 `HandleAdd/HandleRemove`，使用 `checkVisibility=false` 避免客户端视野差异影响锁步实体生命周期；端点无效（不存在/无 UnitNative/unit=null/零句柄）时不调用原生并回收请求，颜色设置异常先写回句柄状态且不中断系统，销毁失败保留唯一清理记录并按 0.5/1/2s（封顶 5s）退避重试，不丢弃仍可能存活的句柄。
- 变形：新增 `UnitFormState`/`UnitFormNativeState`/`UnitFormHelper`/`UnitFormNativeSystem` + `UnitFormLifecycleSystem`，显式 `restoreModel`，来源实体失效/移除（含纯 ECS/零句柄单位）、显式 `Clear` 与原生 Remove 销毁前恢复模型；`Remove` 严格匹配来源，`Clear` 强制清除；已失效的非默认来源在写入前直接拒绝，不覆盖当前有效形态；缺少恢复模型在 Helper 入口拒绝；无 UnitNative 的 Remove 保留 ECS 状态安全跳过。
- 缴械：复用现有 `NoAttack` → `ControlStateNativeRequest` → `DzUnitDisableAttack`，补单 Store 串联、多来源/免疫/解除回归。
- 能力型状态（参考 xlik）：`Combat.cs` 新增属性 `Invisible`/`DetectRange`/`SightBonus`/`Freeze`（无敌沿用既有 `Invulnerable`），新增 order 49 的 `UnitAbilityProjectionNativeSystem` 做 compare-sync：隐身增删 `Apiv` 派生 `W3FI`；无敌增删标准 `Avul`，只移除投影自己添加的实例（模板自带 `Avul` 不动）；`DetectRange < 50` 视为 0、`>=50` 按 `Floor(v/100+0.5)` 取整封顶 2000，映射 `Adts` 派生 `W3C0..W3CJ`（旧档移除成功后才添加新档）；`SightBonus` 采用 `AwayFromZero` 四舍五入（±0.5→±1）并封顶 ±16665，按 `AIsi` 派生 `W3A*/W3B*` 梯度降序单趟分解为 40 位位图（`sightMask`，每档能力最多开关一次，修正重复同档导致丢加成），按位与目标位图差量同步并逐档确认（部分失败不丢已应用记录、解除/换符号只移除已确认档位）；`Freeze` 投影 `SetUnitTimeScale(0)`/恢复 `1` + 可选 `UnitFreezeTint` 顶点色/恢复白色，并作为 Pause 合成源并入 `ControlStateTransitionSystem`（与 Stun 一致暂停不可行动；`EffectAttachType` 新增 `Overhead`→`overhead` 挂点供头顶特效使用）。能力对象数据放入 `Projects/demo`、`Projects/test` 的 `w3x/table/ability.ini`（61 个对象：1 隐身 + 40 视野梯度 + 20 显隐侦测，`Rng` 为标量字段），沿用现有项目 table 同步与 `obj` 打包，不改 `FrameBuild`；`ControlType.Invulnerable`/`Invisible` 的旧控制请求路径保持只发事件、不写原生。增删以原生返回值为准，失败不推进该项状态、下一帧重试（`Avul` 仅添加成功后才记为投影所有，显隐旧档移除失败时保留旧档并阻止换档）；每秒核对“目标仍生效且已应用”的能力是否被原生重置清除并补回，补回失败只清除对应档位/项记录，解除/换档中的项不参与补回；状态绑定 `UnitNative` 句柄并在句柄变更时对新句柄重新对账（旧句柄须由生命周期路径先销毁）。变形覆盖契约明确：已有活动形态（含失效来源/`Clear` 尚未经 Native 收尾的窗口）沿用最初 `restoreModel` 基线，后续传入的恢复值不改变基线。

## 主要改动文件

| 文件 | 改动 |
|---|---|
| `War3Frame/Src/Helpers/ControlPresentationRegistry.cs`（新增） | 控制附着特效配置与 ECS 特效生命周期入口（Sync 守卫、无配置安全降级） |
| `War3Frame/Src/Components/ControlState.cs`、`Systems/ControlStateTransitionSystem.cs`、`Helpers/UnitHelper.cs` | `ControlVisualAttachment`、Stun 进入/退出/清理创建或销毁附着特效 |
| `War3Frame/Src/Systems/Native/EffectNativeSystem.cs` | `RequireUnitAttachmentTag` 强制附着不降级到原点特效；创建前已有销毁请求直接回收；零句柄安全跳过 |
| `War3Frame/Src/Systems/Native/UnitNativeSystem.cs`、`UnitMoveSpeedNativeSystem.cs`（新增）、`Components/Unit/Units.cs`、`Helpers/AttributeHelper.cs` | 移速 compare-sync 独立到 order 47 系统、基线捕获与属性回填、快照第三项；Root 移速 0 与控制同轮投影；固定/百分比首建移速回填 |
| `War3Frame/Src/Systems/Unit/UnitFormLifecycleSystem.cs`（新增） | 无 UnitNative 单位也随来源失效清理 `UnitFormState` |
| `War3Frame/Src/Systems/Native/UnitNativeRequestSystems.cs` | Root/NoPath `SetUnitPathing` 进入关闭/解除恢复修正 |
| `War3Frame/Src/Helpers/ChainLightningHelper.cs`（新增）、`Systems/Ability/ChainLightningEffectSystem.cs`（新增）、`Systems/Native/LightningNativeSystem.cs`（新增） | 链式选敌/衰减、技能链效果步骤、原生连线句柄生命周期与端点校验 |
| `War3Frame/Src/Components/Ability/EffectSpec.cs`、`Helpers/EffectChainBuilder.cs`、`Helpers/AbilityEffectHelper.cs`、`Systems/Ability/AbilityEffectSystems.cs`、`Systems/Unit/AttackSimulationSystem.cs`、`Components/Unit/Units.cs` | ChainLightning 效果步骤与 payload、攻击链视觉请求/配置、共享选敌接入 |
| `War3Frame/Src/Components/NativeCombatProjections.cs`（新增）、`Helpers/UnitFormHelper.cs`（新增）、`Systems/Native/UnitFormNativeSystem.cs`（新增）、`Systems/Native/UnitRemoveNativeSystem.cs` | 变形模型 ECS 状态、显式恢复模型、来源失效/销毁收敛 |
| `War3Frame/Src/Components/Attribute/Combat.cs`、`Components/NativeCombatProjections.cs`、`Systems/Native/UnitAbilityProjectionNativeSystem.cs`（新增） | 能力型状态属性、`UnitFreezeTint`/`UnitNativeAbilityProjectionState`、原生能力/时间缩放/着色 compare-sync 投影 |
| `Projects/demo/w3x/table/ability.ini`（新增）、`Projects/test/w3x/table/ability.ini`（新增） | 自定义能力对象数据（`W3FI`、`W3A0..J`/`W3B0..J`/`W3C0..J`） |
| `Projects/Regression/NativeCombatProjectionRegression.cs`（新增）、`Program.cs` | 9 个原生投影回归用例（含能力开关序列、`Avul` 保护与 `ability.ini` 一致性） |
| `War3Frame/Library/JassVM/Native.cs`、`Projects/Regression/JassVmNativeArgsRegression.cs` | `CallNative` 支持 `JHandle` 派生实参（修复 `YDApi` 特效调用崩溃）及回归 |
| `War3Frame/Src/Components/Effects.cs`、`Systems/Native/EffectNativeSystem.cs`、`Systems/ControlStateTransitionSystem.cs` | `EffectAttachType.Overhead`（`overhead` 挂点）；`Freeze` 并入 `Pause` 合成 |
| `Projects/test/Scripts/Process/NativeCombatManualScenario.cs`（新增）、`Projects/test/Program.cs` | 环境变量门控的手动原生投影观察场景（数字键切换） |
| `README.md` | 补充原生战斗投影使用要点 |
| `openspec/changes/add-native-combat-projections/specs/native-combat-projections/spec.md`、`specs/native-state-projection/spec.md`（delta） | 新契约与 Root/NoPath 映射修正 |

## 验证

- SDK Debug 全量回归 **283/283**、Release **283/283**。
- 新增回归覆盖：眩晕多来源/销毁/无配置/无原生目标/零句柄/创建前销毁；Root 生产顺序（UnitNative→AttrCalc→Control）移速、基线恢复与百分比减速默认基线；闪电链 Builder 端到端单跳/衰减/落点连线、攻击链视觉、原生句柄创建/到期/异常/无效端点/非有限时长；变形来源删除自动恢复、优先级/旧来源、UnitNative 缺失、原生 Remove 恢复、Async 守卫，以及连续覆盖（旧来源失效/`Clear` 窗口）保留最初恢复基线；缴械单 Store 串联、多来源/免疫与 Root 寻路开关；能力型投影无属性不调用、隐身/无敌/显隐/视野/冻结开关序列、模板自带 `Avul` 不重复添加且解除不移除、视野 +350/-350/+10000 与跨符号直接切换、视野 0.5/2.5 取整、显隐 49/50 边界与 100→800 直接换档、移除失败保留旧档重试、多来源叠加、无 UnitNative/零句柄跳过、添加失败不记应用并重试、`Avul` 添加成功才取得所有权、原生重置丢失能力后周期补回、句柄换绑重新对账、视野梯度部分添加失败立即归零不残留、核对轮与解除同帧移除失败不补回已移除档位、核对补回失败后立即解除无残留调用、核对轮同单位另一项投影变更时仍补回丢失能力；`ability.ini` 按分段校验 61 个对象及父对象/字段/档位值，确认 `Rng` 为标量且无未用 `W3FJ`。
- 复核修复（reviewer + critic）：处理了来源生命周期缺失（含纯 ECS/零句柄）、无原生目标视觉降级与零句柄全链跳过、Sync/Async 守卫、Root 当轮投影与基线回填、显式 `MoveSpeed=0` 保护区、Root 与首个移速贡献同轮归零、其他移速首次贡献入口、闪电句柄异常/端点/衰减/NaN/保留退避重试、旧来源误删/失效来源覆盖边界、单 Store 回归与任务工件不一致等问题。本轮 reviewer 复审的 findings 均已修复：原生增删失败不推进状态并重试、`Avul` 所有权后置、值不变时周期核对补回、视野梯度改为 40 位位图逐档差量同步（部分失败不丢记录）、核对只补回目标仍生效的已应用项且不受单位级变化跳过、显隐 `<50`/视野 `AwayFromZero` 与中点规则同步到公共契约、变形连续覆盖沿用最初 `restoreModel` 基线、回归/对象计数与注释同步。reviewer 最终复验 verdict 为 `approve with nits`，唯一 P2（同一核对轮中另一投影变更时仍须补回丢失能力）已补回归用例并复跑通过。
- `openspec validate add-native-combat-projections --strict` 与 `--all --strict`（23 passed）通过。

## 客户端手动验证（2026-12-29，用户授权）

- 环境：设置 `WAR3FRAME_MANUAL_PROBE=1` 后运行 `run test -b`（JIT/Debug，窗口化）；场景 `Projects/test/Scripts/Process/NativeCombatManualScenario.cs`，数字键切换并肉眼观察，日志前缀 `MNP`。
- 结果（用户确认 `符合预期`）：`1` 眩晕（头顶白色 `ThunderclapTarget` + 暂停）、`2` 定身（不可移动）、`3` 缴械（不可攻击）、`4` 闪电链（3 木桩逐跳衰减）、`5` 变形+缴械（绵羊/恢复步兵）、`6` 隐身、`7` 显隐/反隐（左侧隐身木桩可见）、`8` 视野（+2000 后远处木桩可见）、`9` 无敌、`0` 冻结（变蓝且不可行动）均符合预期。
- 修复的客户端问题：
  - `War3.CallNative` 两个重载未识别 `JHandle` 派生实参，`YDApi.EXSetEffectSpeed/EXSetEffectXY` 等直接传 `JEffect` 时抛 `InvalidCastException` 导致 `war3.exe` 崩溃；已支持 `case JHandle v => values[i] = Convert.ToInt32(v.Handle)`，并在 `JassVmNativeArgsDispatch` 增加 JHandle 参数回归。
  - 手动场景最初缺少 `UIInput.Root` 导致 `UIInput.Pump` 丢弃按键队列；改为挂不拦截鼠标的全屏根节点。
  - 眩晕特效模型改为头顶白色 `ThunderclapTarget` + `EffectAttachType.Overhead`（新增 `overhead` 挂点映射）；`Freeze` 并入 `Pause` 合成，与眩晕同样不可移动/行动。
- 手动场景由环境变量门控、默认不启用，已写入 README 客户端验证章节；验证后已关闭客户端并清理临时地图与日志。

## 剩余风险

- 客户端仅由手动场景覆盖了主要表现，以下未做专门验证：`DzSetUnitModel` 复杂模型/多人同屏表现、`SetUnitMoveSpeed` 下限与界面显示、`SetUnitPathing` 改变 `NoPath` 行为的边界、闪电链长持续时间/多单位并发、冻结颜色在非英雄单位上的表现、多客户端同步下的能力投影一致性；SDK 覆盖 ECS 请求/状态/句柄配对、能力开关调用序列与编译桩，归档记录保留该客户端风险。
- 变形来源生命周期依赖调用方把限时来源设为独立可删除实体；未建立跨客户端配置一致性校验，地图需在同步初始化注册 `ControlPresentationRegistry` 配置。
- 闪电连线采用请求创建时的静态端点坐标，不持续跟随移动单位；需要跟随时后续扩展。
- 能力型投影依赖项目 `w3x/table/ability.ini` 的 61 个自定义能力对象：旧项目缺失该文件时 `UnitAddAbility` 对未定义 rawcode 静默无效（`Projects/demo`、`Projects/test` 已内置，`new` 从 demo 复制）。冻结解除按默认时间缩放 `1`/顶点色白色恢复，无法保留单位原有自定义值；冻结期间修改 `UnitFreezeTint` 不热更新。变形连续覆盖始终以首次投影的 `restoreModel` 为基线，地图若在连续覆盖中改变基线需先 `Clear` 并等待一次 Native 收尾。
