# 任务：harden-sync-module

## 0. 提案

- [x] 0.1 盘点同步模块缺口
- [x] 0.2 用户要求按顺序全部落地

## 1. S3 + S4 注册健壮性

- [x] 1.1 `Register` 参数校验与重复注册幂等
- [x] 1.2 未初始化时原生环境抛异常、非原生只登记处理器
- [x] 1.3 新增 `Unregister`

## 2. S1 + S6 分发与解析

- [x] 2.1 `Dispatch` 隔离处理器异常并记录日志
- [x] 2.2 `TryDecodeFloat`、公开 `TryBase36ToInt`
- [x] 2.3 `DecodeFloat` 失败抛 `FormatException`

## 3. S2 发送者透传

- [x] 3.1 `UISyncRequest.player`
- [x] 3.2 `UISyncBridge.Consume` 增加 `Action<JPlayer,string>` 重载
- [x] 3.3 `UISyncResolveSystem` 传入发送者

## 4. 验证

- [x] 4.1 `correctness` 74/74
- [x] 4.2 Debug/Release 全量 177/177
- [x] 4.3 `openspec validate harden-sync-module --strict`
