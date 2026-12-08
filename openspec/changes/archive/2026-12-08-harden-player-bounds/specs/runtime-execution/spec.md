## ADDED Requirements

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
