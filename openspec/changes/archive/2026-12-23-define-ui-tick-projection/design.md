# 设计：UI 主 tick 脏投影与子控件原生父节点（D5）

## 主 tick 投影

- `UIContext` 增加活动上下文登记：`UIKit.Build` 成功创建根宿主时登记，`UIKit.Dispose`/根销毁时移除；`UIContext.Default` 仍作为默认上下文的静态门面。
- 在 `Game.War3Init` 主计时器回调中，完成 `UIInput.Pump`、`UISyncBridge.Flush`、`Root.Update`、`Tick?.Invoke` 后调用 `UIInput.ProjectAll()`：
  - 遍历活动上下文，若 `Context.Root` 存在且未销毁、`UIRuntime.NativeReady` 为真，则调用 `Root.FlushLayout()`。
  - `FlushLayout` 已有 `LayoutDirty` 快速返回，因此无变化 tick 不解析、不调用 `DzFrameSet*`。
- `UIInput.Pump` 输入派发前的 `FlushLayout` 保留，保证命中测试使用最新布局。
- 处理 `UIContext.Default` 无 UIKit 根时的空引用：没有根则跳过。

## 子控件原生父节点

- 复合控件先创建自身 `Handle`，随后创建子控件时使用 `Handle` 而不是构造参数 `parent`。
- 需要调整的构造点：
  - `UIButton`：`Icon = new UITexture(Handle, iconPath)`
  - `UISlot`：`Icon`、`CountText` 使用 `Handle`
  - `UITooltip`：`Title`、`Description` 使用 `Handle`
  - `UILayout`/`UIKit` 层宿主的原生父节点仍为上级根宿主
- ECS 层级仍通过 `AddChild` 与锚点表达，原生父节点与 ECS 父节点保持一致；销毁顺序由现有 `Destroy()` 递归先行保证。

## 测试计划

- 无输入修改 `Position`/`Size`/`Alpha`/`Text`：一次 tick 后原生 setter 调用一次；连续 tick 无修改零调用。
- 输入命中前布局未脏/已脏场景保持既有交互回归通过。
- `UITooltip`/`UIButton`/`UISlot` 子控件 `ParentHandle` 等于复合控件 `Handle`。
