## ADDED Requirements

### Requirement: CLI 配置拷贝与中断收尾

`appsettings.yml` SHALL 使用 `PreserveNewest` 拷贝到输出目录，MUST NOT 覆盖比仓库配置更新的输出副本。`-b` / `-r` 的帮助文本 SHALL 描述实际模式（JIT / AOT）。`run` 与 `multi` SHALL 使用与 `Ctrl+C` 关联的取消令牌；首次中断 SHALL 取消当前构建，受控子进程按既有清理范围结束，暂存地图 SHALL 被删除，CLI 返回非零。第二次中断 MAY 允许默认强制终止。被取消的子进程 SHALL 记录为警告而非失败错误。

#### Scenario: 中断构建

- **WHEN** `run` 构建期间收到第一次 `Ctrl+C`
- **THEN** 当前子进程按既有清理范围结束，暂存 `.w3x` 被删除，CLI 返回非零

#### Scenario: 配置副本较新

- **WHEN** 输出目录的 `appsettings.yml` 比仓库副本新
- **THEN** 构建不覆盖输出副本

#### Scenario: 文档与实际模式一致

- **WHEN** 查看 `-b` / `-r` 帮助
- **THEN** `-b` 描述 JIT 模式，`-r` 描述 AOT/Release 模式
