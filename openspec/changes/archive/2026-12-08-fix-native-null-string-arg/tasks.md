# 任务：fix-native-null-string-arg

## 0. 提案

- [x] 0.1 读码确认 null 落到 default 分支触发 NRE
- [x] 0.2 用户要求继续原生模块

## 1. 回归先行（先红）

- [x] 1.1 新增 `N1-native-null-string`
- [x] 1.2 旧代码确认 `NullReferenceException`

## 2. 实施

- [x] 2.1 `CallNative` 参数循环增加 null 检查（ArgumentException）
- [x] 2.2 `CallNative<T>` 同样处理

## 3. 验证

- [x] 3.1 `correctness` 68/68
- [x] 3.2 Debug/Release 全量 171/171
- [x] 3.3 `openspec validate fix-native-null-string-arg --strict`
