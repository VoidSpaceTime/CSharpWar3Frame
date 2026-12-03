# 任务：fix-ui-key-event-optin

## 0. 提案

- [x] 0.1 写 `proposal.md` / spec delta
- [x] 0.2 用户要求按环境修复（2026-12-03）

## 1. 实施

- [x] 1.1 按事件组独立探测 pointer / move / wheel / resize / key
- [x] 1.2 新增 `UIInput.EnableKeyEvents`（默认 false）
- [x] 1.3 缺失组与未启用按键各输出一行诊断

## 2. 验证

- [x] 2.1 原版 1.27 直接启动：指针全 0，降级生效
- [x] 2.2 YDWE 启动 + `EnableKeyEvents=false`：`run test -b` 退出 0，客户端存活，无崩溃事件
- [x] 2.3 YDWE 启动 + `EnableKeyEvents=true`：复现 `0xc0000005`，证明默认关闭必要
- [x] 2.4 `build` / `runtime` 组回归（41/41、10/10、correctness 32/32）
- [x] 2.5 `openspec validate fix-ui-key-event-optin --strict`；写 `summary.md`
