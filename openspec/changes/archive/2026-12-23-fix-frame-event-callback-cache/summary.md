# 实施总结：缓存 UI Frame 事件回调注册

`light` / `R1 Focused`，2026-12-23 用户批准继续处理 backlog。新增内部 `FrameEventRouter`，按 `(frame, eventId)` 缓存稳定派发委托与当前回调；同一模式重复注册只更新回调而不调用原生注册，同步/异步模式切换时才重新注册；`FrameHelper.Destroy(frame)` 清理该 frame 绑定；`FrameHelper.OnEvent/OnClick/OnMouseEnter/OnMouseLeave` 改走路由器且公开签名不变。新增 `UI-frame-event-callback-cache` 回归，全量 SDK 回归 **232/232** 通过（`correctness` 110），`openspec validate fix-frame-event-callback-cache --strict` 通过。未启动 War3/WE，未创建 Git commit。
