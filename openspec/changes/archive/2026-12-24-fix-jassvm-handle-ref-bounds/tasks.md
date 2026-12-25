# Tasks

## 1. 边界保护

- [x] 1.1 `JassVM.GetHandleReference` 增加 VM/下界/上界/负值校验，允许索引 0。
- [x] 1.2 `JassVM.SetHandleReference` 增加 VM、目标指针、handleContext 空指针保护。
- [x] 1.3 更新 `War3.GetHandleReference` 注释契约。

## 2. 回归与验证

- [x] 2.1 扩展 `HandleRefFastcallRegression` 覆盖索引 0、上界、负/零 handle、空 VM、空目标指针。
- [x] 2.2 Release 重建与全量 SDK 回归通过。
- [x] 2.3 写 summary、归档；不创建 Git commit。
