## ADDED Requirements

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
