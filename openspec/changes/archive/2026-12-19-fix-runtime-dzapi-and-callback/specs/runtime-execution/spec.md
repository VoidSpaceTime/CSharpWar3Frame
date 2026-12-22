# Runtime Execution Delta

## MODIFIED Requirements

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
