## ADDED Requirements

### Requirement: WE 标记按内容判定
`.we` 标记 SHALL 记录打包地图与项目 `w3x/` 的内容摘要；回同步 MUST 以摘要判断是否真的变化，MUST NOT 仅凭标记存在就覆盖项目文件。

#### Scenario: 地图未变化
- **WHEN** WE 打开后地图未重新打包，标记仍存在
- **THEN** 只消费标记，不解包、不回写项目

#### Scenario: 双方都变化
- **WHEN** 地图与项目 `w3x/` 自 WE 打开后都发生变化
- **THEN** 先把项目 `w3x/` 备份到 `.temp/<project>.backup-<时间戳>/`，再回写并记录备份路径

#### Scenario: 旧格式标记
- **WHEN** 标记为空文件或不含摘要
- **THEN** 按项目侧已变化处理，回写前先备份
