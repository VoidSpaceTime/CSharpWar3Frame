# 任务：launch-client-without-ydwe

## 0. 提案

- [x] 0.1 写 `proposal.md` / spec delta
- [x] 0.2 用户指示「按你怎么启动游戏的来」

## 1. 实施

- [x] 1.1 `ValidateConfig` 放宽：启动器可选
- [x] 1.2 `LaunchAdditionalAsync` 增加直接启动分支
- [x] 1.3 新增 `UsesDirectClientLaunch`
- [x] 1.4 `build` 组更新断言

## 2. 验证

- [x] 2.1 `Regression` Release 0 error
- [x] 2.2 `build` 组 10/10
- [ ] 2.3 真实 `run test -b`：配置加载通过，但被外部资源包缺失阻塞（`war3mapFont/文泉驿等宽微米黑….ttf`）
- [ ] 2.4 `openspec validate launch-client-without-ydwe --strict`
