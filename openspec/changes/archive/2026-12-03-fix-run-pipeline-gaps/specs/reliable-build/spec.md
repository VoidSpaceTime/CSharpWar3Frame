## ADDED Requirements

### Requirement: 地图 callback 契约在仓库内一致
Template 与仓库内项目的 callback SHALL 使用同一组可识别声明；`run` 改写 callback 时 MUST 写出合法的 Jass 声明（`boolean IsNative`），并保留原有行尾。

#### Scenario: 仓库内项目执行 run
- **WHEN** 对 demo、test 或由 `new` 创建的项目执行 `run`
- **THEN** callback 校验通过，输出的 callback 含 `boolean IsNative = true` 或 `false`，且不含 `bool IsNative`

#### Scenario: callback 缺少声明
- **WHEN** 项目的 callback 缺少 `IsNative` 声明
- **THEN** `run` 失败，错误信息指出缺失的声明及期望写法
