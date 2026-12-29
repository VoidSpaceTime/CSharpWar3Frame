# runtime-execution Specification

## Purpose
定义默认 ECS 执行链、时间守恒、Buff/Once/装备生命周期，以及属性 Store 归属和技能等级重算的运行时契约。

## Requirements

### Requirement: 默认执行链可用
默认系统注册 SHALL 仅包含已实现的执行能力，并在搜索之前更新空间索引；不通过吞异常掩盖未实现系统。

#### Scenario: 无请求启动
- **WHEN** 初始化默认系统树且没有物品请求
- **THEN** 不因未实现的物品 Native 占位抛异常，空间索引系统处于正确顺序

### Requirement: 调度时间守恒
系统 SHALL 区分调度余量和未交付真实时间，每份经过时间只交付一次；Immediate 每 tick 执行。

#### Scenario: 非整除间隔
- **WHEN** 以 0.01 秒输入更新间隔 0.03125 秒的系统
- **THEN** 已交付时间加未交付时间等于累计输入，误差仅限浮点容差

### Requirement: Buff 时间与续期一致
Buff SHALL 使用实际 delta，补跳不超过其存活区间；续期后过期阶段标记不得覆盖新的正剩余时间。周期 Buff 的存活余数不足一个 tick 间隔时 MUST NOT 产生额外 tick。带周期行为的限时 Buff 在到期后 MUST 先完成这次存活时间的周期观察，然后才允许领域回收。

#### Scenario: 过期待清理时续期
- **WHEN** DurationExpired 已设置但 Buff 尚未清理，此时成功续期
- **THEN** 无效的过期标记清除，Buff 按新持续时间继续存在

#### Scenario: 卡顿补跳
- **WHEN** 存活 Buff 一次经过多个 tick 间隔
- **THEN** 在存活区间内产生对应次数行为，不用常量更新频率替代真实时间

#### Scenario: 不足一个间隔的尾段不补跳
- **WHEN** 周期 Buff 的存活时间不是 tick 间隔的整数倍，且一次更新推进的时间超过其寿命
- **THEN** tick 次数等于存活时间除以 tick 间隔后向下取整
- **AND** 最后不足一个间隔的余数不产生额外 tick

#### Scenario: 尾段观察后才回收
- **WHEN** 带周期行为的限时 Buff 到达寿命并被打上 DurationExpired
- **THEN** 周期消费者先观察这段已封顶的存活时间并完成应有的完整间隔 tick
- **AND** 观察完成前不得删除该 Buff
- **AND** 观察完成后的同一次更新内删除该 Buff

#### Scenario: 无周期行为不延迟回收
- **WHEN** 没有周期 tick 的限时 Buff 到达寿命并被打上 DurationExpired
- **THEN** 领域回收不等待周期观察
- **AND** 同一次更新内删除该 Buff

### Requirement: Once 策略消费唯一
Once 规则 SHALL 在首次命中时立即消耗，实体删除可延迟到安全阶段。

#### Scenario: 同轮多事件
- **WHEN** 同轮存在两个通过条件的事件
- **THEN** 同一个 Once 规则仅执行一次动作

### Requirement: 装备状态往返
同 owner/slot 的装备请求 SHALL 仅在已装备时视为幂等；重新装备恢复状态和属性请求且不重复计数。

#### Scenario: 卸下再装备
- **WHEN** 已装备物品进入同槽背包后再次装备
- **THEN** 恢复 ItemEquippedTag 和属性应用，清除移除请求，槽位数量不增加

### Requirement: 归属与等级重算
属性实体 SHALL 创建在其 owner 所属 Store；技能等级重算 SHALL 更新与创建时相同的数值及施法阶段参数。

#### Scenario: 独立 Store
- **WHEN** 非全局 Store 的单位首次创建属性
- **THEN** 属性及所有链接均属于该 Store

#### Scenario: 施法阶段随等级变化
- **WHEN** 技能升级使 LevelValue 定义的前摇、后摇或引导参数变化
- **THEN** 重算系统写入新等级解析值并保持计算脏标记契约

### Requirement: 远程攻击在弹道到达后结算

系统 SHALL 在消费 `AttackType.Ranged` 的 `UnitAttackedRequest` 时创建跟踪弹道，并 SHALL NOT 在弹道到达前创建 `DamageRequest`。弹道到达后，系统 SHALL 按弹道创建时记录的攻击力快照创建 `DamageRequest`，其 `damageSrc` MUST 为 `Ranged`。近战分支 MUST 保持直接结算。

#### Scenario: 远程命中

- **WHEN** 攻击者形态为 `Ranged`、攻击力快照大于 0，且其攻击弹道进入 `ProjectileArrived`
- **THEN** 系统创建一条指向原目标的 `DamageRequest`，伤害等于该快照，且请求实体上的 `UnitAttackedRequest` 已在弹道创建时删除

#### Scenario: 远程飞行中不结算

- **WHEN** 远程攻击弹道仍处于 `PendingStart` 或 `InFlight`
- **THEN** 系统不创建该次攻击的 `DamageRequest`

#### Scenario: 近战保持直接结算

- **WHEN** 攻击者形态为 `Melee` 或没有 `AttackTypeState`，且攻击力大于 0
- **THEN** 系统在消费 `UnitAttackedRequest` 时直接创建 `damageSrc` 为 `Melee` 的 `DamageRequest`，不创建弹道

### Requirement: 闪电链按跳数衰减并在无目标时停止

系统 SHALL 以 `UnitAttackedRequest.target` 为第一跳结算闪电链，并 SHALL 在攻击射程内选择尚未命中的后续敌对目标。每一跳的伤害 MUST 按该跳序号乘以衰减系数。找不到下一跳时，系统 MUST 停止且不得结算空目标。

#### Scenario: 链跳

- **WHEN** 攻击者形态为 `Chain`，攻击力大于 0，且第一跳目标射程内存在另一个尚未命中的敌对单位
- **THEN** 系统按跳序创建多条 `DamageRequest`，后一跳伤害等于前一跳伤害乘以衰减系数

#### Scenario: 无后续目标

- **WHEN** 攻击者形态为 `Chain`，且第一跳目标射程内没有其他可命中的敌对单位
- **THEN** 系统只结算第一跳，不创建目标为空的 `DamageRequest`

### Requirement: 攻击弹道过期后不结算

攻击弹道在收到 `ProjectileExpireRequest` 并进入过期终态后，系统 SHALL 放弃该弹道的攻击结算，且 MUST NOT 创建 `DamageRequest`。过期请求 MUST 挂在弹道 effect 实体上，MUST NOT 携带字段。超距与超时的判定语义以本变更 `design.md`「接口冻结：弹道超距/超时」为准。

#### Scenario: 超距联动

- **WHEN** 一枚带攻击结算 payload 的弹道 effect 被写上 `ProjectileExpireRequest` 并完成过期终态
- **THEN** 系统移除攻击结算 payload，且不创建 `DamageRequest`

#### Scenario: 到达优先于过期

- **WHEN** 同一帧弹道既进入到达阈值又满足超距或超时
- **THEN** 系统只发出到达请求，不发出 `ProjectileExpireRequest`，并按到达路径结算

### Requirement: 弹道超距或超时后过期且不结算

系统 SHALL 在弹道飞行中检测最大距离与最大存活时间，并在任一条件成立且本帧未到达时，把过期意图写到该弹道实体上。最大距离小于或等于 0 MUST 表示不启用超距，不得被解释成立刻过期。最大存活时间小于或等于 0，或弹道未携带存活上限，MUST 表示不启用超时。超距与超时 MUST 走过期，MUST NOT 走到达。过期后系统 MUST NOT 结算该弹道的到达效果或伤害。

直线弹道在启用最大距离且累计飞行距离达到该距离时 MUST 过期，MUST NOT 再被当作到达。累计飞行距离 MUST 从弹道首次进入飞行时的位置起算，且 MUST 包含追踪弹道。存活时间 MUST 只在飞行期间累加，首次进入飞行的那一帧 MUST NOT 累加。

同一帧既到达又满足超距或超时时，系统 MUST 只按到达处理。

过期终态 MUST 销毁弹道视觉、标记该效果已过期，并 MUST 发出可被触发器观察的独立过期事实。该事实 MUST 在事件清理边界之前发出，且 MUST NOT 由监听者删除。系统 MUST NOT 因过期移除攻击结算载荷；攻击载荷的丢弃由攻击结算变更负责。

#### Scenario: 超距过期

- **WHEN** 弹道的最大距离大于 0，且自首次进入飞行后的累计飞行距离达到该距离，同时本帧未进入到达阈值
- **THEN** 弹道进入过期终态，视觉被销毁，不产生到达标记、到达效果或伤害请求，并存在一条指向该弹道的独立过期事实

#### Scenario: 直线飞完最大距离不再到达

- **WHEN** 直线弹道启用了大于 0 的最大距离，且飞行距离达到该距离
- **THEN** 弹道过期，不进入到达，不执行其到达效果

#### Scenario: 超时过期

- **WHEN** 弹道携带大于 0 的最大存活时间，飞行中的已存活时间达到该上限，且本帧未到达也未超距
- **THEN** 弹道进入过期终态，不产生到达标记或伤害请求，并存在一条独立过期事实

#### Scenario: 未启用时不因 0 立刻过期

- **WHEN** 弹道的最大距离小于或等于 0，且未携带大于 0 的最大存活时间
- **THEN** 系统不因距离或时间写出过期意图

#### Scenario: 到达优先于过期

- **WHEN** 同一帧弹道进入到达阈值，同时累计距离或存活时间也达到上限
- **THEN** 系统只按到达处理，不写出过期意图，不发出过期事实

#### Scenario: 攻击载荷在过期后仍留待攻击结算丢弃

- **WHEN** 带攻击结算载荷的弹道因超距或超时进入过期终态
- **THEN** 本管线不创建伤害请求，且不移除该攻击结算载荷

### Requirement: 伤害结算对缺失来源与缺失生命属性安全

伤害结算 SHALL 允许来源为空：来源相关的属性读取按 0 处理，不得抛异常。只有目标拥有 `Health` 属性且结算后生命小于或等于 0 时，系统才 SHALL 判定死亡；没有 `Health` 属性的目标 MUST NOT 因伤害被击杀。

#### Scenario: 无来源的近战伤害

- **WHEN** 一条近战伤害请求的来源为空
- **THEN** 该请求正常结算并被删除，同轮其他伤害请求照常结算

#### Scenario: 无生命属性的存活单位受到 0 伤害

- **WHEN** 一个存活且没有 `Health` 属性的单位受到 0 伤害
- **THEN** 该单位仍然存活

### Requirement: 死亡单位不恢复资源也不被治疗

拥有生命周期且已死亡的单位，生命与法力的周期恢复 SHALL 跳过；指向它的治疗请求 SHALL 被删除，且 MUST NOT 修改生命或产生 `HealEvent`。

#### Scenario: 尸体回血

- **WHEN** 有生命恢复属性的单位死亡后经过 1 秒
- **THEN** 其生命当前值保持死亡时的值

#### Scenario: 治疗尸体

- **WHEN** 对已死亡单位结算一条治疗请求
- **THEN** 生命不变，不产生 `HealEvent`

### Requirement: 复活与出池时生命回满

单位从复活等待回到存活，或从单位池取出回到存活时，系统 SHALL 把 ECS `Health` 当前值设为其最终值。

#### Scenario: 复活后受击

- **WHEN** 单位死亡后复活，随后受到小于其生命上限的伤害
- **THEN** 单位仍然存活，生命为上限减去该伤害

### Requirement: 资源当前值不超过最终值

属性最终值重算后，若当前值大于最终值，系统 SHALL 把当前值降到最终值；系统 MUST NOT 因重算提高当前值。

#### Scenario: 护盾上限归零

- **WHEN** 护盾当前值为 100，提供护盾上限的修改器被移除并重算
- **THEN** 护盾当前值为 0，下一次伤害不被吸收

### Requirement: Buff 实例以 buffId 与目标属性区分

同一单位上，相同 `buffId` 且相同目标属性的 Buff SHALL 视为同一实例并按刷新规则处理；目标属性不同时 SHALL 各自创建实例。按 `buffId` 移除时 MUST 移除该单位上全部同名实例。

#### Scenario: 同名 Buff 作用于两个属性

- **WHEN** 对同一单位先以 buffId "x" 施加生命 +10，再以 "x" 施加法力 +5
- **THEN** 生命修改值仍为 10，法力存在一个值为 5 的 Buff
- **AND** 按 "x" 移除后两个 Buff 都不存在

### Requirement: 永久 Buff 可以叠层

持续时间小于或等于 0 的可叠层 Buff，在以 `AddStack` 或 `RefreshAndStack` 重复施加时 SHALL 增加层数，直到上限。

#### Scenario: 永久叠层

- **WHEN** 对单位两次施加上限为 3 的永久可叠层 Buff
- **THEN** 该 Buff 层数为 2

### Requirement: 移除技能时回收其属性贡献

技能从单位移除时，系统 SHALL 删除以该技能为来源的全部属性修改器，并使受影响属性重算。

#### Scenario: 移除被动技能

- **WHEN** 带法力恢复 +0.75 贡献的技能装入槽位后被移除
- **THEN** 单位法力恢复最终值回到装入前的值

### Requirement: 效果管线不在查询循环内做结构变更

按 key 移除长期视觉特效时，系统 SHALL 先收集匹配实体，再在查询结束后发出销毁请求。

#### Scenario: 移除带 key 的特效

- **WHEN** 效果链执行 `RemoveByKey`，且存在匹配的视觉特效
- **THEN** 匹配特效得到销毁请求，不抛结构变更异常

### Requirement: 搜索类父效果不自行结算

带区域搜索或线形搜索的父效果 SHALL 只生成子效果，MUST NOT 自己结算伤害、治疗、Buff 或地面区域。子效果的目标坐标 SHALL 取命中目标的位置。

#### Scenario: 单位目标的线形伤害

- **WHEN** 对单位目标释放带线形搜索与伤害的技能，主目标在线上
- **THEN** 主目标只收到一条伤害请求

### Requirement: 曲线弹道以首帧位置为起点

曲线类弹道 SHALL 在首次推进时记录起点，此后按固定起点与当前终点插值；抛物线高度 SHALL 相对起点高度计算，到达时回到起点高度。

#### Scenario: 抛物线弹道

- **WHEN** 速度 100 的抛物线弹道飞向 1000 距离外的目标，每次推进 0.1 秒
- **THEN** 约 100 次推进后到达，到达时高度等于起点高度

### Requirement: 效果管线写入实体所属 Store

效果管线产生的伤害、治疗、Buff、区域反应请求与事件 SHALL 写入产生它的效果、区域或目标实体所属的 Store。

#### Scenario: 独立 Store 的伤害效果

- **WHEN** 在非全局 Store 中结算一个伤害效果
- **THEN** 伤害请求出现在该 Store 中

### Requirement: 周期结算保留时间余数

地面区域周期伤害 SHALL 在每次结算后保留超出间隔的时间余数。引导 tick 次数 SHALL 等于引导总时长除以 tick 间隔后向下取整。

#### Scenario: 引导整数倍时长

- **WHEN** 引导时长 2 秒、tick 间隔 0.5 秒的技能完整引导
- **THEN** 共触发 4 次引导 tick

### Requirement: 同步请求消费异常不重放

UI 同步请求在分发后 SHALL 被删除，即使消费处理器抛出异常。

#### Scenario: 处理器抛异常

- **WHEN** 某个同步前缀的处理器抛出异常
- **THEN** 该请求实体已被删除，下一轮不再分发

### Requirement: 附着特效的目标已删除时不访问目标

创建原生附着特效时，若附着目标实体已被删除，系统 SHALL NOT 读取该目标的组件，并 SHALL 按点特效创建。

#### Scenario: 目标先于特效原生创建被删除

- **WHEN** 附着特效首次同步前其目标单位实体已被删除
- **THEN** 同步不抛异常，同轮其他特效正常获得原生句柄

### Requirement: 可选原生能力缺失时降级
`War3Init` SHALL 在可选子系统依赖的原生能力不可用时跳过该子系统并继续完成初始化，且 MUST NOT 让整个初始化失败。缺失 Dz/KK 的 DzAPI 时，同步注册、同步发送、客户端尺寸读取与 UI 事件注册必须按各自能力独立降级并输出诊断；不得调用地址为 0 的原生函数。

#### Scenario: DzAPI 不可用
- **WHEN** 客户端未加载 Dz/KK 插件，`DzTriggerRegisterSyncData`、`DzGetClientWidth`、`DzGetClientHeight` 等 DzAPI 函数地址为 0
- **THEN** 跳过原生同步 prefix 注册、跳过 UI 输入注册和客户端尺寸读取，输出警告
- **AND** 玩家实体、预置单位接管、攻击事件桥、主计时器仍照常启动
- **AND** `War3Init` 不抛异常

#### Scenario: DzAPI 可用
- **WHEN** 客户端已加载 Dz/KK 插件
- **THEN** UI 输入按原行为注册鼠标、滚轮、移动与按键事件，UI 同步桥按既有注册规则工作

### Requirement: 弹道视觉按配置模型自动创建与销毁
当 `ProjectileData.model` 非空且 `ProjectileData.effectEntity` 为空时，`ProjectileSystem` SHALL 在弹道启动帧按起点创建位置型特效实体（`EffectBase` + `Position`），并把该实体回写到 `effectEntity`。视觉实体 SHALL 随后按弹道位置逐帧同步，并在到达或过期时通过既有销毁链路收到销毁请求。若发射器实体带 `ProjectileModel` 且 `scale` 为有限正数，视觉实体的 `EffectBase.sizeScale` SHALL 使用该值。已显式提供 `effectEntity` 的弹道 MUST NOT 被重复创建视觉。

#### Scenario: 配置模型自动出视觉
- **WHEN** 弹道首帧启动，`model` 非空且未提供 `effectEntity`
- **THEN** 创建视觉实体，模型与配置一致，并写回 `effectEntity`

#### Scenario: 视觉跟随弹道
- **WHEN** 弹道持续飞行
- **THEN** 视觉实体位置随弹道位置更新

#### Scenario: 到达销毁
- **WHEN** 弹道到达目标
- **THEN** 自动创建的视觉实体收到 `EffectDestroyRequest`

#### Scenario: 显式视觉优先
- **WHEN** 创建时已提供 `effectEntity`
- **THEN** 不创建额外视觉实体，沿用原实体

### Requirement: 控制 Buff 刷新遵守无敌与免疫吸收
刷新已存在的控制类 Buff（`RefreshDuration` / 叠层刷新）时，贡献值 SHALL 与首次施加一致地经过吸收判定：目标处于无敌或对应免疫期间时贡献为 0；解除后再次刷新 SHALL 恢复为配置值。吸收只影响写入的贡献，MUST NOT 改变 Buff 的持续时间与层数语义；贡献值未变化时 MUST NOT 打 `AttrDirty`。

#### Scenario: 无敌期间施加
- **WHEN** 目标处于无敌，施加控制 Buff
- **THEN** Buff 贡献为 0

#### Scenario: 解除无敌后刷新
- **WHEN** 无敌解除，再次施加/刷新同一个控制 Buff
- **THEN** 贡献更新为配置值

#### Scenario: 无敌期间刷新
- **WHEN** 目标重新进入无敌，再次刷新同一个控制 Buff
- **THEN** 贡献回到 0，无敌结束后不产生延迟控制

### Requirement: 特效原生句柄先写回 ECS 再同步
`EffectNativeSystem` SHALL 在查询循环之外创建原生特效句柄，并在创建成功后立即把 `EffectNative` 写回 ECS，再执行位置、外观、动画与销毁同步。创建失败（0 句柄）MUST NOT 写 `EffectNative`，并 SHALL 回收该视觉实体。MUST NOT 采用"循环内创建、循环外统一写回"的顺序，避免同步阶段异常导致句柄丢失。

#### Scenario: 同步阶段异常
- **WHEN** 某特效创建句柄后，同轮后续原生同步调用抛异常
- **THEN** 已创建句柄仍保存在 ECS 中，不丢失、不重复创建

#### Scenario: 创建失败
- **WHEN** 原生特效创建返回 0
- **THEN** 不写 `EffectNative`，视觉实体被回收

### Requirement: 玩家索引必须校验
`PlayerHelper.GetPlayer` SHALL 校验索引位于 `[0, Players.Length)`，越界 MUST 抛 `ArgumentOutOfRangeException`。`SetAllianceBit` SHALL 校验目标玩家索引位于联盟位数组范围内。`InitializePlayers` SHALL 在替换静态镜像前校验所有 `player.index` 位于 `[0,16)`；校验失败 MUST NOT 修改静态镜像。`InitializePlayers` 只在游戏开始时调用一次，重复调用会重置联盟状态与 dirty 标记。

#### Scenario: 越界查询
- **WHEN** 以等于玩家数量或负数的索引调用 `GetPlayer`
- **THEN** 抛出 `ArgumentOutOfRangeException`

#### Scenario: 越界结盟
- **WHEN** 结盟目标索引超出联盟位数组
- **THEN** 抛出 `ArgumentOutOfRangeException`，不写任何联盟位

#### Scenario: 非法初始化
- **WHEN** 传入 `player.index` 超出 `[0,16)` 的数组
- **THEN** 抛异常且静态玩家镜像保持不变

### Requirement: 单位终态收尾只在 Disposing 阶段执行
`UnitHelper.CleanupFinalizeEntityDispose` SHALL 只对 `UnitLifecyclePhase.Disposing` 的单位执行收尾；其它阶段（含 Alive/Death/Corpse/Pooled）MUST 抛出 `InvalidOperationException` 且 MUST NOT 删除实体或回收附属对象。收尾必须在原生移除（`UnitRemoveNativeSystem`）之后调用。

#### Scenario: 错误阶段调用
- **WHEN** 对 Alive 单位调用终态收尾
- **THEN** 抛异常，实体与附属对象保持不变

#### Scenario: Disposing 阶段
- **WHEN** 对 Disposing 单位调用终态收尾
- **THEN** 移除光环/物品/技能/属性并删除实体

### Requirement: 单位入池清理临时状态
`UnitHelper.RequestPool` SHALL 在进入 Pooled 前删除单位身上剩余时长为非负的 Buff，并移除该单位拥有的光环实体。永久 Buff（剩余时长 -1）、装备、技能与属性贡献 MUST 保留。出池 SHALL NOT 重放 `OnGranted`。

#### Scenario: 带限时负面状态入池
- **WHEN** 带眩晕/减速/DoT 的单位进入单位池
- **THEN** 这些限时 Buff 被删除，出池后不再带旧状态

#### Scenario: 永久 Buff 与装备
- **WHEN** 带永久 Buff、装备或技能的单位入池再出池
- **THEN** 永久 Buff、装备与技能保持不变

### Requirement: 弹道视觉按发射实例独立
弹道规格中的 `effectEntity` SHALL 被视为视觉模板，MUST NOT 被多枚弹道直接共享。`ProjectileSystem` 在启动帧 SHALL 检查视觉归属：若视觉不属于当前弹道，则创建独立视觉实体，复制模板外观（模型优先使用弹道配置），并挂 `ProjectileVisualOwner`。模板实体 MUST 保留，弹道到达/过期只销毁自己的视觉。

#### Scenario: 两枚弹道共享模板
- **WHEN** 两枚弹道使用同一 `effectEntity` 模板启动
- **THEN** 它们各自获得独立视觉实体，均不等于模板，位置互不覆盖

#### Scenario: 首枚到达
- **WHEN** 第一枚弹道到达并销毁自身视觉
- **THEN** 第二枚弹道的视觉仍然存在

#### Scenario: 模板保留
- **WHEN** 弹道视觉被克隆
- **THEN** 模板实体不被删除、不被移动

### Requirement: 伤害事实驱动拥有者被动行为
系统 SHALL 在本 tick 的 `DamageEvent` 上触发技能被动行为：对伤害受体，遍历其 `AbilityOwner` 链接的技能并触发 `OnOwnerDamaged`，效果目标为伤害来源；对伤害来源，遍历其技能并触发 `OnOwnerDealDamage`，效果目标为被伤害单位。死亡拥有者 MUST NOT 触发。行为只创建效果实体，结算仍由既有效果管线完成。

#### Scenario: 拥有者受到伤害
- **WHEN** 单位拥有 `OnOwnerDamaged` 技能并受到伤害
- **THEN** 生成该行为的效果链，目标为伤害来源

#### Scenario: 拥有者造成伤害
- **WHEN** 单位拥有 `OnOwnerDealDamage` 技能并造成伤害
- **THEN** 生成该行为的效果链，目标为被伤害单位

#### Scenario: 死亡拥有者
- **WHEN** 拥有者已死亡
- **THEN** 不触发被动行为

### Requirement: 技能被动触发点覆盖命中、死亡、装备、卸下与周期

`AbilityBehaviorTrigger` SHALL 支持 `OnHit`、`OnDeath`、`OnEquip`、`OnUnequip`、`Periodic`，Builder SHALL 提供对应入口。`OnHit` SHALL 在近战/远程伤害事实下触发伤害来源的技能，目标为被伤害单位；`OnDeath` SHALL 在 `UnitHelper.KillUnit` 产生的 `UnitDiedEvent` 上触发死者技能，目标为击杀者（可能为空）；`OnEquip`/`OnUnequip` SHALL 在物品挂载/解除成功后触发拥有者技能，目标为拥有者；`Periodic` SHALL 按 `AbilityPeriodicState.interval` 周期触发。除该死亡事件上的 `OnDeath` 外，死亡拥有者 MUST NOT 触发被动行为。

#### Scenario: KillUnit 触发亡语
- **WHEN** 拥有 OnDeath 技能的 Alive 单位经 `KillUnit` 进入 Death 并广播 `UnitDiedEvent`
- **THEN** 产生该 OnDeath 行为的效果
- **AND** 不因此允许已死亡单位触发 OnHit、OnOwnerDamaged 或周期被动

#### Scenario: 攻击命中
- **WHEN** 拥有 OnHit 技能的单位以近战/远程造成伤害
- **THEN** 触发该技能行为，目标为被伤害单位

#### Scenario: 拥有者死亡
- **WHEN** 拥有 OnDeath 技能的单位死亡
- **THEN** 触发该技能行为，目标为击杀者

#### Scenario: 装备与卸下
- **WHEN** 物品成功挂载或解除
- **THEN** 拥有者技能分别触发 OnEquip / OnUnequip

#### Scenario: 周期触发
- **WHEN** 技能配置 Periodic(interval) 且时间达到间隔
- **THEN** 触发一次行为，未到间隔时不触发

### Requirement: 技能被动连锁有深度上限
技能被动触发 SHALL 读取事件标记的 `chainDepth`：超过 `TriggerChainRules.MaxDepth` 的事件 MUST NOT 触发被动；未超限时 SHALL 以 `chainDepth + 1` 创建被动效果。效果管线由效果实体创建 `DamageRequest` / `HealRequest` / `BuffApplyRequest` 时 SHALL 复制效果实体的 `TriggerChain.depth`，结算系统 SHALL 把请求链深写入下一跳事件标记。`OnDeath` 同样遵守该上限；装备与周期被动从 0 起算；`OnUnequip` SHALL 继承物品卸下/销毁来源的链深，来源链深超过 `MaxDepth` 时 MUST NOT 展开被动效果。

#### Scenario: 超过上限
- **WHEN** 伤害事件链深大于 `MaxDepth`
- **THEN** 被动不触发、不产生新效果

#### Scenario: 边界深度
- **WHEN** 伤害事件链深等于 `MaxDepth`
- **THEN** 被动仍触发并创建链深为 `MaxDepth + 1` 的效果

#### Scenario: 链深传递
- **WHEN** 链深为 3 的伤害事件触发造成伤害的被动
- **THEN** 被动效果实体链深为 4，产生的伤害请求与下一跳事件链深也为 4

#### Scenario: 卸下被动继承来源链深并受限
- **WHEN** 物品因链深为 17 的消耗/销毁被卸下，拥有者配置 `OnUnequip` 被动
- **THEN** 卸下事件保留链深 17，`OnUnequip` 被动不展开新效果；普通销毁链深为 0 时正常触发

### Requirement: Buff 周期伤害经统一伤害结算
Buff 的周期伤害动作 SHALL 生成与其他伤害来源结构一致的 `DamageRequest`（外层 `source`/`target` 有效），并 MUST 经 `DamageResolveSystem` 扣减目标生命。

#### Scenario: DoT 跳伤
- **WHEN** 单位带有周期伤害 Buff，且 Buff tick 系统与伤害结算系统同时运行
- **THEN** 每跳扣减目标生命，并产生一条 `DamageEvent`

### Requirement: 空间查询跳过已删除实体
空间网格查询 SHALL 跳过上次重建后被删除的实体，MUST NOT 访问它们的组件；攻击模拟 MUST NOT 因上一轮中断而重复结算或重复删除请求。

#### Scenario: 重建前删除实体
- **WHEN** 实体在网格重建后被删除，随后在下一次重建前执行空间查询
- **THEN** 查询不抛异常，结果不含该实体

### Requirement: 在途效果容忍施法者或技能已删除
效果管线 SHALL 在施法者或来源技能已删除时按“无来源”处理：跳过依赖它们的步骤并完成该效果；MUST NOT 抛异常或让效果停留在待结算状态。

#### Scenario: 在途效果来源被删除
- **WHEN** 弹道、区域或线形效果在途期间，其来源技能与施法者被删除
- **THEN** 后续推进或结算不抛异常，效果按完成/过期路径回收

### Requirement: 资源当前值夹紧容忍负的最终值

Health、Mana 等资源属性写入当前值时 SHALL 以 `0` 为下界、以 `max(0, finalValue)` 为上界；final 为负时 MUST NOT 抛异常，当前值写为 0。负法力回复或负最终法力值 MUST NOT 产生负的 ECS 当前法力。

#### Scenario: 负法力回复
- **WHEN** 存活单位的 ManaRegen 使当前法力低于 0
- **THEN** Mana.current 为 0

#### Scenario: 负法力最终值
- **WHEN** Mana.finalValue 小于 0 并执行恢复系统
- **THEN** Mana.current 为 0

#### Scenario: 生命上限被压到负数
- **WHEN** 修改器使 Health 的 final 小于 0，随后结算伤害或治疗
- **THEN** 请求被消费且不抛异常，Health 当前值为 0

### Requirement: 新移动任务清除旧任务终态

`UnitHelper.MoveToTask` 开始新任务时 SHALL 移除该实体上已有的 `MoveTaskState`；新任务完成前 MUST NOT 向调用方暴露上一个任务的 `completed` 或 `cancelled` 终态。旧任务的 `MoveCommand`/`MoveContinuation` 由既有替换规则处理。

#### Scenario: 已完成任务后再次发起任务
- **WHEN** 单位上一个 `MoveToTask` 已完成（或已取消），再次调用 `UnitHelper.MoveToTask`
- **THEN** 新任务完成前单位没有 `MoveTaskState`
- **AND** 新移动命令与 `ExecuteTask` 后续存在，到达后状态变为 `completed`

### Requirement: 无效玩家名称不产生重复原生同步异常

`PlayerHelper.SetName` SHALL 拒绝 null 名称且 MUST NOT 写入 `PlayerNative.name` 或 `PlayerDirty`。`PlayerNativeSyncSystem` 遇到已存在的 null 名称时 MUST NOT 调用 `JassApi.SetPlayerName`，SHALL 跳过该字段并清除该玩家的 `PlayerDirty`，继续处理其余字段与其他玩家。

#### Scenario: SetName 传入 null
- **WHEN** 调用 `PlayerHelper.SetName(ref player, null)`
- **THEN** 抛出 `ArgumentNullException`，`PlayerDirty` 不因本次调用新增

#### Scenario: 已存在 null 名称玩家参与同步
- **WHEN** 一个 `PlayerNative` 实体名称为 null 且带 `PlayerDirtyFlags.Name` 进入 `PlayerNativeSyncSystem`
- **THEN** 不同步玩家名称、不抛异常、dirty 标记被清除，其他玩家和字段继续同步

### Requirement: 无效特效模型不阻塞原生特效同步

`EffectHelper.CreatePosition` 与 `EffectHelper.CreateAttached` SHALL 拒绝 null、空或空白模型并在创建实体前抛出 `ArgumentException`。`EffectNativeSystem` 遇到 `EffectBase.model` 为 null/空白时 MUST NOT 调用原生特效函数，SHALL 按零句柄回收该特效实体，并继续处理同轮其余特效。

#### Scenario: 空模型直接进入原生特效系统
- **WHEN** 一个 `EffectBase { model = null }` 实体存在于场景并进入 `EffectNativeSystem`
- **THEN** 不调用 `AddSpecialEffect*`、不抛出异常，实体被删除
- **AND** 同轮其他有效或无效特效仍正常处理

### Requirement: 无效 owner 的计时任务只回收计时组件

当 `TimerTask.owner.IsNull` 时，`TimerTaskSystem` SHALL 移除承载实体上的 `TimerTask` 组件，MUST NOT 删除该实体或其它组件/标签。`TimerTask.owner` SHALL 指向业务宿主；计时组件不拥有实体生命周期。

#### Scenario: owner 未设置

- **WHEN** 宿主实体带有 `TimerTask` 且 `owner` 为空
- **THEN** 推进后宿主实体仍存在，`TimerTask` 被移除

#### Scenario: owner 已删除

- **WHEN** 宿主实体带有 `TimerTask` 且其 `owner` 指向已删除实体
- **THEN** 推进后宿主实体仍存在，`TimerTask` 被移除

#### Scenario: 正常计时不受影响

- **WHEN** 宿主实体带有有效 `owner` 的到期 `TimerTask`
- **THEN** 计时任务仍按原语义触发并按 `mode` 移除或续期

### Requirement: 玩家联盟初值从原生读取

`Game.War3Init` SHALL 通过 Native 层读取每个玩家对的原生 `GetPlayerAlliance` 快照并写入 `PlayerAllianceState.bits`，使 ECS 默认阵营与地图原生联盟设置一致。初始化 SHALL NOT 写入 `PlayerDirty`；`PlayerHelper` MUST NOT 直接调用原生 API；无快照的工具/回归初始化保持默认（自身 Ally、其余 Enemy）。

#### Scenario: 原生同盟玩家

- **WHEN** 地图原生设置中玩家 0 与玩家 1 为同盟且共享视野
- **THEN** 初始化后 ECS 中两者关系为 Ally 且 Vision 位为真
- **AND** 玩家 0/1 均无 `PlayerDirty`

#### Scenario: 无快照默认初始值

- **WHEN** 工具或回归调用无快照的 `PlayerHelper.InitializePlayers`
- **THEN** 自身为 Ally，其余玩家为 Enemy

### Requirement: 原生联盟标志映射规则

`PlayerAllianceState.FromNativeFlags` SHALL 把原生联盟标志映射为 ECS 联盟位：`Passive=false` 为 Enemy；`Passive=true` 且任一 `HELP_REQUEST`/`HELP_RESPONSE`/`SHARED_SPELLS` 为真时为 Ally；仅 `Passive=true` 时为 Neutral；`SHARED_VISION`/`SHARED_CONTROL`/`SHARED_ADVANCED_CONTROL` 分别映射 Vision/Control/FullControl 位。

#### Scenario: 原生中立与敌对

- **WHEN** 原生仅开启 `ALLIANCE_PASSIVE` 或全部关闭
- **THEN** ECS 关系分别初始化为 Neutral 与 Enemy

#### Scenario: 共享控制标志

- **WHEN** 原生开启 `SHARED_CONTROL` 或 `SHARED_ADVANCED_CONTROL`
- **THEN** ECS 对应 Control / FullControl 位为真

### Requirement: 事件监听系统默认节拍与顺序契约

读取事件实体的监听系统 SHALL 使用 `SystemKind.Interval` 注册，`order` MUST 小于 `EventCleanupSystem` 的 132，且 MUST NOT 实现 `ITimedSystem` 声明正间隔（使用 Root 默认节拍）。监听系统 SHALL 显式标记 `[EventListenerSystem]`；违反契约的系统 MUST 在声明位置报编译错误且不生成注册。

#### Scenario: 默认节拍监听系统

- **WHEN** 框架系统带 `[EventListenerSystem]` 且注册为 `SystemKind.Interval`、order < 132、未实现 `ITimedSystem`
- **THEN** 生成器正常生成注册，系统与 `EventCleanupSystem` 使用同一 Root 节拍并先于清理执行

#### Scenario: 自定义间隔被拒绝

- **WHEN** 带 `[EventListenerSystem]` 的系统实现 `ITimedSystem` 或注册为 `SystemKind.Immediate`
- **THEN** 生成器在声明位置报错，且不生成该系统注册

#### Scenario: 清理边界或之后被拒绝

- **WHEN** 带 `[EventListenerSystem]` 的系统 order ≥ 132
- **THEN** 生成器在声明位置报错，且不生成该系统注册
