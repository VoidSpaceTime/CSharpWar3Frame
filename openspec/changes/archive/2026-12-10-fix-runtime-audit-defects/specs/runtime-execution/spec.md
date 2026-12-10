## ADDED Requirements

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
写入资源属性当前值时 SHALL 以 `max(0, final)` 为上界；final 为负时 MUST NOT 抛异常，当前值写为 0。

#### Scenario: 生命上限被压到负数
- **WHEN** 修改器使 Health 的 final 小于 0，随后结算伤害或治疗
- **THEN** 请求被消费且不抛异常，Health 当前值为 0
