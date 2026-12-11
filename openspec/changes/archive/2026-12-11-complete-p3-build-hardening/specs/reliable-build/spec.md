## ADDED Requirements

### Requirement: CI 与 ANSI 路径缓解

仓库 SHALL 提供可在 Windows 上执行的 CI 脚本，构建回归宿主并运行 `generator`、`correctness`、`build` 三组。JIT callback 写入构建目录前 SHALL 先创建目录，并 SHALL 优先写入 8.3 短路径；路径不存在或系统禁用短名时 MUST 回退到规范化原路径。

#### Scenario: 本地/CI 回归

- **WHEN** 在 Windows 上执行 CI 脚本
- **THEN** 回归宿主构建成功，三组全部通过，任一失败返回非零

#### Scenario: 非 ASCII 构建目录

- **WHEN** 构建目录包含非 ASCII 字符
- **THEN** callback 的 `ModulePath` 使用可用的短路径；短名不可用时回退原路径且构建继续
