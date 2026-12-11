# 任务：complete-p3-build-hardening

## 0. 提案

- [x] 0.1 确认剩余 P3：生成器缓存、CI、ANSI 路径

## 1. 实施

- [x] 1.1 `SystemGenerator` 改为记录 + bool provider
- [x] 1.2 `UnitTemplateGenerator` 改为三属性 provider + 记录
- [x] 1.3 `SchemaRegistrationGenerator` 改为记录 + bool provider
- [x] 1.4 `NativePath.Shorten` 与 callback 短路径
- [x] 1.5 `eng/ci.ps1` 与 GitHub Actions workflow
- [x] 1.6 回归 `native-path-shortens-non-ascii`，更新 callback 断言

## 2. 验证

- [x] 2.1 `generator` 10/10
- [x] 2.2 `correctness` 85/85
- [x] 2.3 `build` 22/22
- [x] 2.4 Debug/Release 全量 190/190
- [x] 2.5 `eng/ci.ps1` 本地通过
- [x] 2.6 `openspec validate complete-p3-build-hardening --strict`
