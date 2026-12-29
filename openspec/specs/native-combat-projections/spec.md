# native-combat-projections Specification

## Purpose

定义战斗类效果到 War3 原生表现的投影契约：眩晕暂停与可选附着特效、定身移速投影、闪电链 ECS 结算与原生连线句柄、变形模型覆盖与来源生命周期、缴械开关，以及隐身/无敌/显隐侦测/视野加成/冻结等能力型状态的 compare-sync 投影；统一要求业务与 Helper 层不直接调用原生 API，Native 层为唯一执行与句柄配对点。

## Requirements

### Requirement: 控制表现与原生投影保持分层

所有眩晕特效、定身移速、闪电链连线与变形模型投影 SHALL 由 `Systems/Native` 下的原生执行/投影系统完成；Helper 与预设 MUST NOT 直接调用 `JassApi`/`DzApi`/`YDApi`。所有原生句柄创建 MUST 相邻 `HandleHelper.HandleAdd`，销毁前 MUST `HandleHelper.HandleRemove`，并由同一 Native 系统承担创建与销毁。

#### Scenario: 无 UnitNative 或零句柄时安全降级
- **WHEN** SDK 回归或单位缺少 `UnitNative`/原生句柄时触发上述投影
- **THEN** 业务 ECS 状态保持正确，原生系统安全跳过调用并清理一次性请求，不抛空指针

### Requirement: 眩晕保留暂停投影并支持可选附着特效

`Stun/CrackFly` SHALL 继续由 `ControlStateTransitionSystem` 合成 `Pause` 并由 `UnitControlNativeSystem` 调用 `PauseUnit`；可选眩晕附着特效 SHALL 复用现有 `EffectBase`/`EffectAttachment`/`EffectNativeSystem` 生命周期，在眩晕有效区间进入时创建一次、离开或单位销毁时销毁一次。未配置特效模型时 MUST 只保留暂停，不内置资源路径。

#### Scenario: 多来源眩晕共享一次特效
- **WHEN** 两个眩晕来源叠加使 Stun 有效值由 0 变正，随后一个来源移除但仍有眩晕
- **THEN** 暂停与特效只在 0↔正跳变时各操作一次，不因第二个来源抖动

### Requirement: Root 投影移速为 0 并可恢复

`UnitNativeSystem` SHALL 按 ECS 控制/属性真相投影原生移速：`ControlHelper.IsImmobilized` 生效时目标值为 0；解除后恢复 ECS `MoveSpeed` 最终值；单位无 `MoveSpeed` 属性时 SHALL 首次同步捕获 `GetUnitDefaultMoveSpeed` 基线并保存，Root 解除后恢复基线。投影采用 compare-sync，值未变化时 MUST NOT 重复调用原生 setter。

#### Scenario: 定身与解除
- **WHEN** 单位为原生单位，施加 Root 后再解除
- **THEN** Root 生效期间原生移速为 0，解除后恢复到 ECS 移速或捕获基线

### Requirement: 闪电链 ECS 结算与原生连线配对

闪电链跳跃选敌、跳数与衰减伤害 SHALL 在 ECS 层确定并产生 `DamageRequest`；每跳 SHALL 产生 `LightningVisualRequest`，由唯一 `LightningNativeSystem` 创建/销毁 `JLightning` 并配对 `HandleAdd/HandleRemove`。无配置或无 `UnitNative` 时 MUST 仍完成 ECS 伤害并清理请求。

#### Scenario: 多跳衰减与句柄清理
- **WHEN** 链式效果命中主目标并在范围内命中多个敌人
- **THEN** 每跳按衰减生成伤害请求与一个连线请求，Native 系统按到期/清理释放每个句柄且无剩余

### Requirement: 变形模型覆盖与来源生命周期

变形 SHALL 通过 ECS `UnitFormState`/等价状态记录目标模型、恢复模型与来源；Native 投影 SHALL 调用 `DzSetUnitModel`，在来源实体失效/移除、显式清除或单位销毁时恢复显式提供的 `restoreModel`。缺少 `restoreModel` 时 MUST 在 Helper/预设参数校验阶段拒绝，不得猜测资源。`Silence` 与减速 Buff 的组合由 `add-ability-preset-library` 负责；本变更只提供模型覆盖投影与来源生命周期收敛。

#### Scenario: 变形来源到期或删除
- **WHEN** 持有目标模型与恢复模型的变形状态生效后，来源实体到期/被驱散/删除
- **THEN** Native 投影恢复为 `restoreModel` 并移除形态状态，不依赖调用方再次手动清理

#### Scenario: 单位原生销毁前恢复
- **WHEN** 单位进入 Remove 生命周期且仍携带已应用的模型覆盖
- **THEN** 在移除原生单位前恢复 `restoreModel` 并清理形态组件

#### Scenario: 连续覆盖沿用最初基线
- **WHEN** 形态 A 已应用（基线 `restore-a`），其来源失效或 `Clear` 后、Native 收尾前又施加形态 B（传入 `restore-b`）
- **THEN** 形态状态沿用 `restore-a` 作为恢复基线，B 解除后恢复 `restore-a` 而非 `restore-b`

### Requirement: 缴械复用现有 NoAttack 映射

缴械 SHALL 以现有 `AttributeHelper.NoAttack` 为 ECS 真相，并复用 `ControlStateTransitionSystem → UnitControlNativeSystem` 的 `DzUnitDisableAttack` 投影；解除、多来源叠加、免疫压制与单位销毁清理 SHOULD 保持正确收敛。

#### Scenario: 缴械开关
- **WHEN** 单位施加缴械后解除
- **THEN** 原生禁用攻击开关进入一次、恢复一次；免疫生效期间不进入禁用

### Requirement: 能力型状态投影由唯一 Native 系统完成

`Invisible`、`Invulnerable`、`DetectRange`、`SightBonus`、`Freeze` SHALL 以 `AttributeHelper` 属性最终值为 ECS 真相，由唯一 Native 系统 `UnitAbilityProjectionNativeSystem` 做 compare-sync；业务/Helper 层 MUST NOT 直接调用原生能力 API。无 `UnitNative` 或零句柄时 MUST 安全跳过且不写投影状态；投影状态只在变化时写回组件。能力增删失败 MUST NOT 推进该项状态并重试，视野梯度 MUST 按档记录确认结果；系统 SHOULD 周期核对目标仍生效的已应用能力并补回；投影状态 SHALL 绑定原生句柄，句柄变化后重新对账。

#### Scenario: 无原生句柄安全跳过
- **WHEN** 单位缺少 `UnitNative` 或其句柄为零，且属性最终值变化
- **THEN** 不调用任何原生能力/时间缩放/着色 API，不写投影状态组件

#### Scenario: 原生增删失败重试
- **WHEN** 能力添加或移除返回失败
- **THEN** 投影状态不推进到目标值，下一帧重新尝试；`Avul` 仅在添加成功后才记为投影所有

#### Scenario: 原生重置后补回能力
- **WHEN** 已投影的隐身/无敌/显隐/视野能力被原生变身或重置清除
- **THEN** 周期核对只补回目标仍生效的已应用能力；补回失败只清除对应档位/项的已应用记录并重试，正在解除的项不补回

#### Scenario: 视野梯度部分失败
- **WHEN** `+350` 的两个档位中一个添加失败另一个成功，随后立即解除或换符号
- **THEN** 已成功档位记入位图并在解除/换档时被移除，失败档位不会被误记或残留

#### Scenario: 句柄换绑重新对账
- **WHEN** 单位的 `UnitNative` 句柄发生变化（换绑前旧句柄应由生命周期路径销毁）
- **THEN** 旧投影状态作废，按新句柄重新应用当前属性对应能力，本投影不触碰旧句柄

### Requirement: 隐身与无敌能力开关

隐身 SHALL 增删自定义 `Apiv` 派生能力 `W3FI`。无敌 SHALL 使用标准 `Avul`；仅移除该投影自己添加的实例，单位模板自带的 `Avul` MUST NOT 被移除。

#### Scenario: 隐身与无敌开关
- **WHEN** 单位为原生单位，施加 `Invisible` 与 `Invulnerable` 属性后再解除
- **THEN** 分别对 `W3FI` 与 `Avul` 各进入一次、解除一次；解除无敌不得移除模板自带的 `Avul`

### Requirement: 显隐侦测与视野梯度映射

`DetectRange < 50` MUST 视为 0（无侦测）；`>= 50` SHALL 按 `Floor(v/100+0.5)` 取整并封顶 2000，映射到 `Adts` 派生能力 `W3C0..W3CJ`，旧档移除成功后再添加新档。`SightBonus` SHALL 按 `AwayFromZero` 四舍五入（±0.5→±1）并限制 ±16665，按 `AIsi` 派生能力 `W3A*`/`W3B*` 降序分解为位图，每档 MUST 至多开关一次。自定义能力对象数据 MUST 由项目 `w3x/table/ability.ini` 提供（`Projects/demo`、`Projects/test` 内置）。

#### Scenario: 显隐半径档位
- **WHEN** `DetectRange` 变为 650 后移除
- **THEN** 添加 `W3C6`（700），移除时删除该能力且不残留旧档

#### Scenario: 视野梯度分解
- **WHEN** `SightBonus` 依次变为 +350、-350、+10000 后移除
- **THEN** 分别添加 `W3A9`+`W3AC`、`W3B9`+`W3BC`、`W3AJ`+`W3AI`+`W3AF`，每个档位只开关一次

### Requirement: 冻结原生表现

`Freeze` SHALL 在进入时调用 `SetUnitTimeScale(0)`，解除时恢复 `1`；单位携带 `UnitFreezeTint` 时在进入时调用一次 `SetUnitVertexColor`，解除时恢复白色 `255,255,255,255`。`Freeze` SHALL 同时作为 `Pause` 合成源进入 `ControlStateTransitionSystem`（与 Stun 一致的暂停，不可移动/行动）。

#### Scenario: 冻结与解除
- **WHEN** 单位携带 `UnitFreezeTint` 并施加 `Freeze` 属性后再解除
- **THEN** 进入时时间缩放置 0 并写入指定顶点色且产生 `Pause` 进入请求，解除时时间缩放恢复 1、顶点色恢复白色且产生 `Pause` 解除请求

#### Scenario: 冻结与眩晕共存
- **WHEN** 单位同时存在 `Freeze` 与 `Stun`
- **THEN** 仅移除其中一个时 `Pause` 保持激活，直到最后一个暂停源解除才恢复
