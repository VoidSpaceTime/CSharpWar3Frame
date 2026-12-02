## ADDED Requirements

### Requirement: 可选原生能力缺失时降级
`War3Init` SHALL 在可选子系统依赖的原生能力不可用时跳过该子系统并继续完成初始化，且 MUST NOT 让整个初始化失败。

#### Scenario: DzAPI 不可用
- **WHEN** 客户端未加载 Dz/KK 插件，`DzTriggerRegisterMouseEventByCode` 地址为 0
- **THEN** 跳过 UI 输入注册并输出一条警告，玩家实体、预置单位接管、攻击事件桥、同步接收与主计时器仍照常启动

#### Scenario: DzAPI 可用
- **WHEN** 客户端已加载 Dz/KK 插件
- **THEN** UI 输入按原行为注册鼠标、滚轮、移动与按键事件
