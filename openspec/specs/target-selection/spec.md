# target-selection Specification

## Purpose
定义基于 ECS 玩家归属、生命周期与显式目标特征的筛选，统一光环归属和贡献回收，并约束空间索引的执行时序。

## Requirements

### Requirement: 统一 ECS 阵营与存活判断
UnitHelper、光环和预设筛选 SHALL 使用同一 ECS 阵营查询；未知归属不默认判敌，规则层不得为填补 TODO 调用原生 API。

#### Scenario: 关系与状态过滤
- **WHEN** 目标具有可解析的玩家归属及生命周期
- **THEN** Self、Ally、Enemy、Neutral 和 Alive/Dead 筛选按相应 ECS 状态决定

### Requirement: 光环归属与贡献一致
光环 SHALL 使用 AuraOwner 作为统一归属，查询、移除、目标差异和贡献回收遵循同一关系。

#### Scenario: 公开入口创建
- **WHEN** 通过 CreateAura 创建影响自身的光环并推进系统
- **THEN** 产生对应 Buff，多轮更新不重复累加同源贡献

#### Scenario: 离开与多来源
- **WHEN** 目标离开一个光环范围或该光环销毁
- **THEN** 只移除该光环拥有的贡献并重算，其他来源不受影响

### Requirement: 空间搜索读取当前索引
空间索引 SHALL 在位置写回后、区域和线形搜索前更新。

#### Scenario: 默认注册的范围查询
- **WHEN** 单位已具有 Position 并在本轮更新位置
- **THEN** 默认执行链中的后续范围查询能够按更新后位置找到该单位

### Requirement: 光环不作用于死亡单位

光环 SHALL NOT 为已死亡的单位创建贡献；光环 owner 死亡时，系统 SHALL 回收该光环的全部贡献，owner 复活后按正常范围判定重新施加。

#### Scenario: owner 死亡

- **WHEN** 光环 owner 死亡并经过一次光环更新
- **THEN** 该光环产生的 Buff 全部被删除

#### Scenario: 目标死亡

- **WHEN** 光环范围内的友方单位死亡并经过一次光环更新
- **THEN** 该单位不再持有该光环的 Buff

### Requirement: 闪电链只跳向存活敌人

闪电链选择后续目标时 SHALL 只选择存活的敌对单位。

#### Scenario: 射程内只有尸体

- **WHEN** 第一跳目标射程内只有已死亡的敌对单位
- **THEN** 系统只结算第一跳

### Requirement: 范围查询可重入

范围与线形查询 SHALL 每次返回独立结果列表；在自定义筛选回调中再次发起查询 MUST NOT 改变外层查询的结果。

#### Scenario: 筛选回调内嵌套查询

- **WHEN** 自定义筛选回调内部再次调用圆形查询
- **THEN** 外层查询返回的目标集合与不嵌套时相同

### Requirement: 空间查询输入必须有界
`SpatialGrid` 的圆、矩形、线段、扇形查询 SHALL 在遍历格子前校验输入：中心/包围盒/半径/半宽/线宽非有限或为负时 MUST 返回空结果且 MUST NOT 进入格子循环。格子坐标换算 SHALL 夹紧到 `int` 范围避免溢出。单次查询的格子跨度超过 4096 时 SHALL 改为扫描已占用格子，并以相同几何条件过滤，保证开销上界为 O(占用格子数)。

#### Scenario: 非有限半径
- **WHEN** 以 `+∞` 或 `NaN` 作为半径调用 `QueryCircle`
- **THEN** 立即返回空结果，不遍历格子

#### Scenario: 负半径
- **WHEN** 半径为负
- **THEN** 返回空结果

#### Scenario: 超大有限半径
- **WHEN** 半径极大（如 1e9）但有限
- **THEN** 走已占用格子扫描，在有限时间内返回所有几何命中的实体

#### Scenario: 非有限矩形边界
- **WHEN** 矩形半宽/半高为 `NaN`
- **THEN** 返回空结果

### Requirement: 范围查询施法者排除规则一致

`GroupHelper` 的圆形、矩形、线形、扇形与最近目标查询 SHALL 在所有参数组合下使用同一施法者规则：目标等于施法者时，仅当预设筛选包含 `TargetFilter.Self` 才保留，否则 MUST 排除。无筛选、自定义筛选、`maxTargets` 与默认快速路径 MUST NOT 改变该规则。

#### Scenario: 默认查询排除施法者

- **WHEN** 以默认 `TargetFilter.None` 查询并调用者位于查询范围内
- **THEN** 结果不包含施法者本人，只包含范围内其他目标

#### Scenario: 自定义筛选不改变施法者规则

- **WHEN** 传入恒通过的自定义筛选器但未指定 `TargetFilter.Self`
- **THEN** 结果与默认查询相同，同样不包含施法者本人

#### Scenario: 显式 Self 命中施法者

- **WHEN** 查询使用包含 `TargetFilter.Self` 的筛选
- **THEN** 施法者本人在范围内时被保留
