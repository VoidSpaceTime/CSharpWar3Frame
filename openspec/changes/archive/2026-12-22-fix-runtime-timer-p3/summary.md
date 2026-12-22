# 实施总结：修复运行时 P3 计时契约

`light` / `R1 Focused`，2026-12-22 用户批准实施。`CastRequestSystem` 移除无效的 `ITimedSystem`/`Interval` 声明并保留 `SystemKind.Immediate`，`SystemGenerator` 对 `Immediate` 系统实现 `ITimedSystem` 在声明位置报 `WFGEN003` 且不生成注册；`TimerTaskSystem` 在 `owner` 为空时只移除 `TimerTask` 组件，不再删除宿主实体，并更新 `TimerTask` 的 owner 契约注释。新增生成器回归与两条运行时回归，Release 重建与全量 SDK 回归 **223/223** 通过（`generator` 15、`correctness` 102），`openspec validate fix-runtime-timer-p3 --strict` 通过。未启动 War3/WE，未创建 Git commit。
