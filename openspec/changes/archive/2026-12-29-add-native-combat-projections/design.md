# 设计：原生战斗效果投影

## 1. 分层边界

- **Preset/Helper 层**：只写 ECS 意图/请求或组件状态（Stun/Root/Silence/NoAttack Buff、`LightningVisualRequest`、`UnitFormState` 等），不调用任何 `JassApi`/`DzApi`/`YDApi`。
- **业务系统层**：`ControlStateTransitionSystem` 维护控制快照与跳变；链式效果系统决定跳数与伤害。
- **Native 执行/投影层**：`UnitControlNativeSystem`（既有控制开关）、`UnitNativeSystem`（MoveSpeed compare-sync）、`LightningNativeSystem`（新增闪电句柄）、`UnitFormNativeSystem`（新增模型投影）以及 `EffectNativeSystem`（既有特效句柄）。

## 2. 既有代码复用

- Stun/CrackFly 的 `Pause` 合成与 `UnitControlNativeSystem` 的 `PauseUnit` 保留；不迁到 `YDApi`。
- Root 的 `SetUnitPathing(false)` 保留；额外移速投影由 `UnitNativeSystem` 承担，避免把同一状态拆成两个业务真相。
- NoAttack 的 `DzUnitDisableAttack` 与 Silence 的 `ACsp` 保留，只补回归验证。
- Stun 附着特效复用 `EffectBase`/`EffectAttachment`/`EffectNativeSystem`：控制系统只创建/销毁 ECS 特效实体，原生 `AddSpecialEffectTarget` 与 `HandleAdd/Remove` 仍在 `EffectNativeSystem` 单点。

## 3. 具体投影细节

### 3.1 眩晕表现

- 新增静态表现配置（例如 `ControlPresentationRegistry.ConfigureStun(model, attachPoint)`）；未配置时不创建特效，仅保留原生暂停。
- `ControlStateTransitionSystem` 在 Stun 快照 0→1 时创建附着特效实体（duration=-1）并挂到单位清理状态；1→0/单位销毁时发 `EffectDestroyRequest`。
- 多来源眩晕共享同一快照位，只在合成状态跳变时操作一次。

### 3.2 Root 移速

- `UnitNativeSystem` 增加 MoveSpeed 投影，目标值：
  - `ControlHelper.IsImmobilized(unit)` 为真 → `0f`；
  - 否则若存在 ECS `MoveSpeed` 属性 → `finalValue`；
  - 否则使用单位首次进入 Native 同步时捕获的 `GetUnitDefaultMoveSpeed` 基线。
- 基线保存在单位/原生同步状态组件中；Root 解除后恢复。使用现有 CompareTolerance/snapshot 避免每帧重复写。
- 新增 `UnitNativeSyncEntry` 或扩展快照容量以容纳第三项投影；不改变 Health/Mana 同步顺序与数值。

### 3.3 闪电链

- 抽取 `AttackSimulationSystem.ResolveChain` 的选敌/衰减为共享 ECS 辅助，技能链预设生成链式效果请求，由链式系统生成逐跳 `DamageRequest` 与 `LightningVisualRequest`。
- `LightningVisualRequest` 含起止实体/坐标、代码名（如 `"CLPB"`）、颜色、持续时间；由 `LightningNativeSystem` 消费。
- Native 句柄生命周期：创建 `JLightning` 后立即 `HandleAdd`；维护到期/失效清理，销毁前 `HandleRemove` 再 `DestroyLightning`。请求携带的 `source/target` 失效或单位销毁时仍按视觉实体独立到期清理，避免泄漏。
- 无 `UnitNative`/零句柄环境安全跳过原生创建，仅删除请求（SDK 回归可测）。

### 3.4 变形

- `UnitFormState`：`model`、`restoreModel`、`source`、`active`、`priority`。
- Native 投影在 `UnitFormNativeSystem` compare-sync 模型字符串：状态变化时调用 `DzSetUnitModel`，结束/来源移除时恢复 `restoreModel`；组件或单位清理时确保恢复一次。
- 同一单位同时只保留一个主变形状态（更高优先级/后应用覆盖；恢复时按当前记录恢复）；不支持嵌套变形回退栈（文档限制）。
- 因为 1.27 无 `GetUnitModel`，`restoreModel` 必须由预设/模板提供；未提供时预设参数校验失败，不在 Native 层猜测。
- 变形附带效果（`Silence` + 减速 Buff + 模型覆盖）由后续 `add-ability-preset-library` 组合；本变更提供模型覆盖投影。限时变形可将来源设为独立 Buff/请求实体；来源实体被删除后 `UnitFormNativeSystem` 自动移除 `UnitFormState` 并恢复 `restoreModel`，单位 Remove 原生移除前也执行一次恢复。

### 3.5 缴械

- 不新增代码路径；预设映射 `Disarm` → `AttributeHelper.NoAttack`。回归覆盖 `UnitControlNativeSystem` 的 `DzUnitDisableAttack(true/false)` 记录与多来源/免疫/解除。

### 3.6 能力型状态（隐身 / 显隐 / 视野 / 无敌 / 冻结）

- **状态真相**：`AttributeHelper.Invisible`、`DetectRange`、`SightBonus`、`Freeze`（`Combat.cs` 注册）与既有 `AttributeHelper.Invulnerable` 都是普通属性实体，由现有 `ModifyHelper`/Buff/免疫体系叠加和计算 `finalValue`；不新建 `ControlType`、不扩 `ControlAttrs`，避免和既有 `ControlType.Invulnerable`/`Invisible` 事件位形成双真相（那两位保持只发事件、`UnitControlNativeSystem` 不写原生）。
- **唯一投影点**：`UnitAbilityProjectionNativeSystem`（`Systems/Native`，order 49，`Interval` 0.03125s，位于属性重算 45 与控制跳变 46 之后；与 `UnitMoveSpeedNativeSystem` order 47 同节拍）用 `Query<UnitNative>` 做 compare-sync：
  - 状态存于 `UnitNativeAbilityProjectionState`（挂在单位实体）：`unitHandle`、`invisibleApplied`、`invulnerableApplied` + `invulnerableAddedByProjection`、`detectRange`、`sightMask`（40 位：0..19=W3A*\，20..39=W3B*）、`freezeApplied`、`freezeTinted`。只在状态变化时写回组件，不做逐帧组件写。
  - 无 `UnitNative` 或零句柄：直接跳过（不建状态、不调用原生）；
  - 能力开关统一走 `TrySetAbility`：先查 `GetUnitAbilityLevel`，需变更时以 `UnitAddAbility`/`UnitRemoveAbility` 返回值确认，失败返回 false 不推进状态。
- **能力映射（参考 xlik）**：

| 属性 | 原生 | 规则 |
|---|---|---|
| `Invisible > 0` | 自定义 `W3FI`（`_parent=Apiv`，`DataA={0}`，`Dur={0}`） | 进入 Add / 解除 Remove |
| `Invulnerable > 0` | 标准 `Avul` | 进入仅当等级 0 时 Add 并记 `invulnerableAddedByProjection=true`；解除仅当该标记为真时 Remove，模板自带 `Avul` 保留 |
| `DetectRange` | 自定义 `W3C0..W3CJ`（`_parent=Adts`，`Rng=100..2000`） | `<50`（含负值/非有限）→ 0（无侦测）；`>=50` 按 `Floor(v/100+0.5)` 取整并封顶 2000；先移除已应用旧档（失败保留旧档并阻止换档），成功后再添加新档 |
| `SightBonus` | 自定义 `W3A0..W3AJ`（`AIsi`，`DataA={v}`）/ `W3B0..W3BJ`（`DataA={-v}`） | `MidpointRounding.AwayFromZero` 取整（±0.5→±1）、封顶 ±16665；按梯度表 `[1..5,10..50,100..500,1000..5000]` 降序单趟分解为位图，**每个档位最多开关一次**；按位与目标位图差量同步，部分失败逐档确认（已成功档位记入位图，失败档位不记） |
| `Freeze > 0` | `SetUnitTimeScale(0)`；可选 `UnitFreezeTint` → `SetUnitVertexColor(r,g,b,a)`；同时并入 Pause 合成 | 进入时采样一次 `UnitFreezeTint`；解除时 `SetUnitTimeScale(1)`，若改过着色则恢复白色 `255,255,255,255`；`ControlStateTransitionSystem` 把 `Freeze` 作为 Pause 合成源之一（与 Stun 一致的暂停/不可行动），解除时恢复 |

- **能力对象数据**：`W3FI`（1 个）+ 视野加/减梯度 `W3A*/W3B*`（20+20 个）+ 显隐侦测 `W3C*`（20 个），共 61 个自定义对象放进项目 `w3x/table/ability.ini`，复用现有 `ProjectResourceToTemp`（同步项目 `table/`）与 w3x2lni `obj` 打包，不改 `FrameBuild` 代码；`Projects/demo` 与 `Projects/test` 已内置该文件，`new` 命令复制 demo，新项目自带。`Avul` 为标准能力，不依赖注入。
- **失败重试与漂移核对**：增删结果以原生返回值为准，失败不推进该能力状态，下一帧重试；`Avul` 只有 `UnitAddAbility` 成功后才标记为投影所有。视野梯度按位图逐档确认，部分成功不会丢失已应用档位记录；换符号/归零时只移除位图中已确认的档位。每秒（`VerifyInterval=1s`）核对“目标仍生效且已应用”的能力是否仍存在（原生变身/重置会清除非永久能力），丢失时补回，补回失败只清除对应档位/项的已应用记录并走常规重试；正在解除或换档的项不参与补回，避免与转换路径互相抵消。核对不依赖本轮是否已有变化。投影状态绑定 `UnitNative` 句柄；句柄变化时整份状态作废并对新句柄重新对账，旧句柄须由生命周期路径在换绑前销毁（本投影不触碰旧句柄）。
- **数值边界**：`DetectRange < 50`（含负值/非有限）视为 0；`>=50` 按 `Floor(v/100+0.5)` 取整并封顶 2000。`SightBonus` 按 `MidpointRounding.AwayFromZero` 四舍五入（±0.5→±1），封顶 ±16665。
- **变形覆盖基线**：`UnitFormHelper.Apply` 在单位已有活动形态（含旧来源失效但 Native 尚未收尾、或刚 `Clear` 尚未收尾的窗口）时沿用最初 `restoreModel` 基线，后续调用传入的恢复值不改变基线；Native 侧也只在首次应用时记录 `UnitFormNativeState.restoreModel`，恢复始终使用该基线。
- **附着挂点**：`EffectAttachType` 增加 `Overhead`（原生 `overhead`），眩晕类头顶特效（如 `ThunderclapTarget`）使用；`EffectAttachType.Head` 仍映射 `head`。
- **已知限制（1.27 原生无读取 API）**：冻结解除按默认 `1` 恢复时间缩放、按白色恢复顶点色；冻结期间修改 `UnitFreezeTint` 不热更新；旧项目若缺 `ability.ini`，`UnitAddAbility` 对未定义 rawcode 静默无效（README 说明从 demo 复制）。以上均记录在 README「已知限制」。

## 4. 测试策略

- SDK 回归用内存 Store + fake/recording Native 桩验证：
  - Stun 特效实体创建/销毁与多来源合并；配置缺失不创建。
  - Root 移速投影状态/基线恢复、compare-sync 只在变化时写；无 `MoveSpeed` 属性时基线捕获路径。
  - 链式选敌跳数/衰减伤害；`LightningVisualRequest` 生成；`LightningNativeSystem` 对有/无 `UnitNative` 的句柄创建/移除配对（桩记录 HandleAdd/Remove 次数）。
  - 变形状态写入/覆盖/恢复、`restoreModel` 缺失拒绝；Silence/减速组合。
  - 缴械转型与恢复。
  - 能力型投影：无属性时不调用；隐身 Add/Remove 一次；无敌用 `Avul` 且模板自带 `Avul` 不重复 Add/不被 Remove；显隐半径 650→`W3C6`（700）且切换移除旧档；视野 +350→`W3A9`+`W3AC`、-350→`W3B9`+`W3BC`、+10000→`W3AJ`+`W3AI`+`W3AF` 每档一次；冻结 `SetUnitTimeScale(0)` + 可选着色，解除恢复 `1` 与白色。
  - 能力数据一致性：`Projects/demo`、`Projects/test` 的 `ability.ini` 含全部被投影系统引用的 rawcode（可由回归或检查脚本校验）。
- 需真实客户端确认的项：`AddLightningEx` 可视化、`DzSetUnitModel` 模型切换与恢复、`GetUnitDefaultMoveSpeed` 行为、`Apiv`/`Adts`/`AIsi` 派生能力与 `Avul` 的隐身/显隐/视野/无敌效果、`SetUnitTimeScale`/`SetUnitVertexColor` 冻结表现；默认不启动 War3，需用户明确同意后单独验证。

## 5. 回滚

移除新增组件/系统与调用点即可恢复既有控制/属性/特效行为；不改变现有事件目录与存档数据。
