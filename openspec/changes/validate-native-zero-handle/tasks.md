# 任务：validate-native-zero-handle

## 0. 提案

- [x] 0.1 确认 0/null 句柄仍被登记与写回
- [x] 0.2 用户要求做 N2

## 1. 回归先行（先红）

- [x] 1.1 新增 `N2-native-zero-handle`
- [x] 1.2 未防护时确认 `NullReferenceException`

## 2. 实施

- [x] 2.1 `HandleHelper` 忽略 null/0 句柄
- [x] 2.2 `NativeEntityIndex` 忽略 null/0 句柄
- [x] 2.3 单位创建失败不写 `UnitNative`、不登记
- [x] 2.4 特效创建失败回收视觉实体

## 3. 验证

- [x] 3.1 `correctness` 69/69
- [x] 3.2 Debug/Release 全量 172/172
- [x] 3.3 `openspec validate validate-native-zero-handle --strict`
- [ ] 3.4 客户端回归（正常创建路径）
