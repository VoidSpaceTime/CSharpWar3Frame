# 任务：diagnose-unconstructible-registrations

- [x] 隔离 SDK 复现 `CS8864` / `CS9035`，确认两个声明仍生成注册且缺少框架定位诊断。
- [x] 用户于 2026-12-06 批准。
- [x] 新增两项先红回归及合法构造对照；旧生成器 5/10，新增两项均失败。
- [x] 实现记录系统拒绝和必填成员构造检查。
- [x] Debug/Release 构建与生成器回归通过，Release 集成回归通过；未启动客户端。
- [x] 严格校验并写总结；正式归档以 `openspec archive` 结果为准。
