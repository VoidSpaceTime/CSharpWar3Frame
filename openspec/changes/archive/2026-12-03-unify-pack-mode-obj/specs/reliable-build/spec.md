## ADDED Requirements

### Requirement: 打包模式统一
`run` 的所有构建模式 SHALL 使用 `obj` 打包，MUST NOT 因 Release 切换到会剔除对象数据的 `slk` 模式。

#### Scenario: 三种模式
- **WHEN** 以 Test、Build 或 Release 执行 `run <project>`
- **THEN** 传给 w2l 的打包模式参数为 `obj`

#### Scenario: Release 产物可创建单位
- **WHEN** 以 `run -r` 产出地图并在客户端加载
- **THEN** 运行期 `CreateUnit` 对标准单位返回有效句柄，不只是初始化通过
