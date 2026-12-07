## ADDED Requirements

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
