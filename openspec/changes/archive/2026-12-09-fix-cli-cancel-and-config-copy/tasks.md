# 任务：fix-cli-cancel-and-config-copy

## 0. 提案

- [x] 0.1 确认 `Always` 覆盖输出配置、帮助文本与实际模式不一致、无 Ctrl+C 处理

## 1. 实施

- [x] 1.1 `appsettings.yml` 改 `PreserveNewest`
- [x] 1.2 `pwd` 注释与校验一致
- [x] 1.3 `-b` / `-r` 帮助文本
- [x] 1.4 `Main` 注册 `Console.CancelKeyPress` 并传递令牌
- [x] 1.5 `ExecuteAsync` 取消日志
- [x] 1.6 回归 `build/run-honors-cancellation`

## 2. 验证

- [x] 2.1 CLI 与 Regression 构建 0 错误
- [x] 2.2 `build` 组 21/21
- [x] 2.3 Debug/Release 全量 188/188
- [x] 2.4 `openspec validate fix-cli-cancel-and-config-copy --strict`
