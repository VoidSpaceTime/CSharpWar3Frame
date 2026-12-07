# 设计：UI 语义子集重构

## 目标形态

```text
UIContext（可实例化，替代静态全局）
├─ ControlHost     GameUI → 根 → 层容器 → 面板（A0 已落地）
├─ ControlTree     节点、可见性、ZIndex、事件
├─ LayoutEngine    ILayout + 脏队列 + min size / size flags / expand
├─ InputRouter     per-context 命中表、capture/hover/focus
├─ Projection      FrameHelper 封装与 Handle 生命周期
└─ Theme           字体/颜色/纹理/边距 + overrides
```

## 布局接口草案

```csharp
public interface ILayout
{
    void Measure(UIControl control, in LayoutInput input, ref LayoutSize size);
    void Arrange(UIControl control, in LayoutRect rect);
}

public readonly struct LayoutSize { public float MinW, MinH; public bool ExpandW, ExpandH; }
```

- `AnchorLayout`：4 anchor + offset；旧 `UIPreset` 映射到 anchor/offset。
- `BoxLayout`：按 `size flags` 分配，先 min size 再 expand 余量。
- `CenterLayout` / `MarginLayout`：只改子矩形。
- 容器只负责 `Measure/Arrange`，不再直接算绝对坐标。

## 脏传播

- `UIControl` 字段变化 → 自身标脏并向父节点冒泡到根。
- 根维护脏队列；`FlushLayout` 只遍历队列，处理完清空。
- `Project` 只投影队列中的控件；无原生变更时不调用 FrameHelper。

## 迁移策略（strangler）

1. 保留 `UIComponent` 公开 API；内部委托到 `UIContext` 默认实例。
2. 旧 `Position/Size/SetPoint/ApplyPreset` 先映射到 `AnchorLayout`，行为不变。
3. 容器类先换成新基类，再逐个补 `GetMinimumSize`。
4. `FrameHelper` 仍是唯一原生出口；控件不新增直接 DzApi 调用。

## 验证门

| 阶段 | 验证 |
|---|---|
| A1 | 现有 UI 场景 + 多面板/动态面板回归 |
| A2 | 纯计算布局单测（anchor 四角、min size、expand、margin） |
| B | Theme 切换回归、resize 重算回归 |
| C | 裁剪/focus 探针结果 + 客户端窗口化确认（需用户同意） |

## 明确不做

- 自绘、IME、手柄导航、动态 `FrameSetPriority`。
- 业务面板（另立变更）。
