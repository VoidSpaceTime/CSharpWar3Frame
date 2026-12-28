# 任务：fix-ui-pointer-native-registration

## 0. 提案与审核

- [x] 0.1 用户确认（真实客户端验证发现的问题，先修后复测）

## 1. 实施

- [x] 1.1 `UIInput.RegisterNative` 指针/移动/滚轮/缩放改字符串函数名注册（trigger action 内、`sync=false`、首个 Sync tick 延迟注册）
- [x] 1.2 更新 `ui-control` 原生事件探测规约
- [x] 1.3 更新/新增回归断言（`UI-pointer-event-registration-path`）

## 2. 验证

- [x] 2.1 真实 OS 鼠标/滚轮/双击/移动与窗口 resize 客户端验证（含自动 resize）
- [x] 2.2 垂直切片客户端验证（JIT + AOT）
- [x] 2.3 SDK Debug/Release 全量回归 261/261
- [x] 2.4 `openspec validate fix-ui-pointer-native-registration --strict` 与 `--all --strict`
- [x] 2.5 清理临时探针，写 `summary.md`，归档
