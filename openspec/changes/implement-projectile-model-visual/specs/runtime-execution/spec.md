## ADDED Requirements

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
