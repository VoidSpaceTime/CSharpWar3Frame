## MODIFIED Requirements

### Requirement: CI 与 ANSI 路径缓解
仓库 SHALL 提供可在 Windows 上执行的 CI 脚本，构建回归宿主并运行 `generator`、`correctness`、`build` 三组。JIT callback 写入构建目录前 SHALL 先创建目录，并 SHALL 优先写入 8.3 短路径；路径不存在或系统禁用短名时 MUST 回退到规范化原路径。`ProcessRequest` SHALL 支持可选环境变量字典并由 `ProcessRunner` 传入子进程；fastcall 句柄回归 SHALL 同时覆盖默认分层编译与 `DOTNET_TieredCompilation=0` 的 x86 子进程。

#### Scenario: 本地/CI 回归

- **WHEN** 在 Windows 上执行 CI 脚本
- **THEN** 回归宿主构建成功，三组全部通过，任一失败返回非零

#### Scenario: 非 ASCII 构建目录

- **WHEN** 构建目录包含非 ASCII 字符
- **THEN** callback 的 `ModulePath` 使用可用的短路径；短名不可用时回退原路径且构建继续

#### Scenario: 子进程环境变量传递

- **WHEN** 使用带 `Environment` 的 `ProcessRequest` 启动子进程
- **THEN** 子进程实际收到指定环境变量；未指定时行为不变
