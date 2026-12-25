# 实施总结：UI 主 tick 脏投影与子控件原生父节点（D5）

`full` / `R2 Targeted`，2026-12-23 用户批准实施。`UIContext` 维护活动上下文登记（`UIKit.Build` 登记、`Destroy` 注销）；`UIInput.ProjectAll` 遍历活动上下文调用根 `FlushLayout()`，仅脏布局解析与投影；`War3Init` 主 tick 在 `Root.Update`/`Tick` 之后调用 `ProjectAll`。`UIButton`、`UISlot`、`UITooltip` 子控件原生父节点改为父控件自身 `Handle`。新增 `UI-tick-projection-without-input` 与 `UI-child-native-parent-uses-own-handle` 回归，全量 SDK 回归 **231/231** 通过（`correctness` 109），`openspec validate define-ui-tick-projection --strict` 通过。未启动 War3/WE，未创建 Git commit。
