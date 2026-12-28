# 任务：fix-native-callback-lifetime

## 0. 提案与审核

- [ ] 0.1 用户审核提案并确认归档

## 1. 实施

- [x] 1.1 `JassVM.CreateJassFunction` 函数名改为非托管持久缓冲区
- [x] 1.2 新增 `War3.GetPersistentNativeString` 持久原生字符串缓存
- [x] 1.3 `DzApi` 事件注册/同步前缀改传持久原生字符串
- [x] 1.4 新增回归断言 `JASS-named-function-name-buffer-persistent`、`NATIVE-persistent-string-registration`

## 2. 验证

- [x] 2.1 客户端实测具名回调在 20 秒后仍可执行（诊断年龄 25 秒通过）
- [x] 2.2 单客户端等待 35 秒后 `A`、`1..5` 动作全部触发，`SLICE DONE PASS`
- [x] 2.3 双客户端 LAN 36 条动作消息收发 digest 一致、`MPV-STATE` 序列一致，含 UI 同步
- [x] 2.4 SDK Debug/Release 全量回归 263/263
- [x] 2.5 `openspec validate fix-native-callback-lifetime --strict`、写 `summary.md`
