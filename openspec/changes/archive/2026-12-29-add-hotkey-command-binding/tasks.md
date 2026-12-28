# 任务：add-hotkey-command-binding

## 0. 提案与审核

- [x] 0.1 用户审核并批准提案（包含玩家自定义热键与修饰键组合）

## 1. 实施

- [x] 1.1 新增 `HotkeyHelper`（`HotkeyKey`/`HotkeyModifiers`、注册、本地键位表、去重、同步发送/接收分发、清理）
- [x] 1.2 组合键支持：修饰键状态跟踪、`修饰键+主键`匹配与冲突判定
- [x] 1.3 本地自定义热键：Rebind（Reject/Swap）、Reset、查询、Export/Import 快照
- [x] 1.4 游戏内捕获：BeginCapture/CancelCapture（暂停派发、捕获组合键、Esc 取消、远程过滤）
- [x] 1.5 新增回归断言（本地触发、组合键、边沿去重、远程过滤、同步分发、未知命令、参数校验、Rebind/冲突/Reset/快照/Capture）
- [x] 1.6 `README.md` 补充快捷键命令绑定、组合键与游戏内改键使用要点

## 2. 验证

- [x] 2.1 SDK Debug/Release 全量回归通过（265/265）
- [x] 2.2 `openspec validate add-hotkey-command-binding --strict`，写 `summary.md`
- [ ] 2.3 真实双客户端 LAN 可选验证（各端不同键位/组合仍同步一致）—本次未执行
- [ ] 2.4 归档提交（用户确认后）
