## ADDED Requirements

### Requirement: 缺少启动器时直接启动客户端
`run` SHALL 在 WE 目录缺少 `bin/YDWEConfig.exe` 时直接启动 `war3.exe`，且配置校验 MUST NOT 因缺少该启动器而失败。

#### Scenario: 无 YDWEConfig
- **WHEN** WE 目录只有 `WE.exe` 或 `KKWE.exe`，没有 `bin/YDWEConfig.exe`
- **THEN** 配置校验通过，`run` 以 `war3.exe -window -loadfile <map>` 启动客户端

#### Scenario: 直接启动缺少地图
- **WHEN** 直接启动模式下未提供地图路径
- **THEN** 返回失败并说明原因

#### Scenario: 存在启动器
- **WHEN** `bin/YDWEConfig.exe` 存在
- **THEN** 仍走原有启动器路径与退出码判定
