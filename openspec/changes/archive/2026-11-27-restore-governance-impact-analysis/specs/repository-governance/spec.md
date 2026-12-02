## ADDED Requirements

### Requirement: 多项目全局影响分析

提案 SHALL 从架构师视角逐项说明本仓库多项目结构的影响面，至少覆盖：`War3Frame/`（运行时框架）、`War3Frame.Generator/`（Source Generator）、`FrameBuild/`（构建编排）、`CSharpWar3Frame/`（CLI / 入口）、`Projects/`（示例、测试、集成验证）。受影响区域 MUST 说明具体改动点；未受影响区域 MUST 说明不受影响的原因，MUST NOT 以省略代替说明。该分析 SHALL 记录在 change 的 `proposal.md` 中。

#### Scenario: 局部改动提案

- **WHEN** 一个提案只改动单个区域，例如仅 `War3Frame/Src/Helpers/` 下的一个 helper
- **THEN** `proposal.md` 的 Impact 段仍逐条列出五个区域，其中受影响区域给出改动点，其余四个各自说明不受影响的原因

#### Scenario: 跨区域改动提案

- **WHEN** 提案同时改动 `FrameBuild/` 与 `CSharpWar3Frame/`
- **THEN** Impact 段说明这两处改动点，并说明 `War3Frame/`、`War3Frame.Generator/`、`Projects/` 为何不需要跟随修改或需要哪些验证
