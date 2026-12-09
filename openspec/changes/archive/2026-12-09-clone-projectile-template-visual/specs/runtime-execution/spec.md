## ADDED Requirements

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
