# Tasks

## 1. 回调缓存实现

- [x] 1.1 新增 `FrameEventRouter`，按 `(frame,eventId)` 缓存稳定派发委托与当前回调。
- [x] 1.2 `FrameHelper.OnEvent/OnClick/OnMouseEnter/OnMouseLeave` 接入路由器，签名不变。
- [x] 1.3 `FrameHelper.Destroy` 清理 frame 的事件绑定。

## 2. 回归与验证

- [x] 2.1 新增 FrameEventRouter 回归：重复注册仅原生一次、回调替换、模式切换重注册、销毁清理。
- [x] 2.2 Release 重建与全量 SDK 回归通过。
- [x] 2.3 写 summary、归档；不创建 Git commit。
