# 总结：fix-ui-key-event-optin

## 结论

UI 按键事件改为显式开启（`UIInput.EnableKeyEvents`，默认 `false`）。DzAPI 各组独立探测，缺失组跳过；按键注册在 YDWE 1.27 环境会触发 `0xc0000005`，默认关闭后 `War3Init` 与客户端启动恢复正常。

## 改动

| 文件 | 改动 |
|---|---|
| `War3Frame/Src/Core/UI/UIInput.cs` | 按事件组探测 pointer / move / wheel / resize / key；新增 `EnableKeyEvents`；缺失与未启用各输出一行诊断 |

## 证据

| 场景 | 结果 |
|---|---|
| 原版 1.27 直接启动 | 全部指针 `0x0`，降级生效，`War3Init` 正常 |
| YDWE 启动，按键关闭 | `run test -b` 退出 0，客户端存活，无崩溃事件 |
| YDWE 启动，按键开启 | `0xc0000005`（coreclr AV），日志停在 `scenarios OK` |
| 重装 KKWE 后 | 现象不变（`Vendor\we` 的 exe 仍为 2026-09-16） |

## 回归

`runtime` 41/41、`build` 10/10、`correctness` 32/32。

## 剩余风险

- 默认配置下键盘 UI 不可用；需要键盘的项目必须显式开启并在目标环境验证。
- 根本原因在 YDWE 侧 JAPI 实现，本次只做框架侧隔离。
