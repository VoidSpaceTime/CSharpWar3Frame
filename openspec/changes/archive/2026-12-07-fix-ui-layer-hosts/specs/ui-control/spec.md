## ADDED Requirements

### Requirement: 固定层级宿主树与动态面板挂载
`UIKit.Build` SHALL 在 `GameUI` 下创建一个不参与命中的根容器，并按 `UILayer` 枚举顺序为每个层创建一个全屏层容器：`Background → Panel → Popup → Modal → Tooltip`。面板根控件 SHALL 原生父节点为所属层容器，并在逻辑树上通过 `AddChild` 挂到同一容器；Tooltip SHALL 挂到 Tooltip 层。`UIInput.Root` SHALL 指向根容器，所有面板共享同一命中与布局树。`Build` 之后调用 `Add` SHALL 立即初始化该面板并挂到对应层，MUST NOT 等待再次 `Build`。`Destroy` SHALL 依次销毁面板、Tooltip、层容器与根容器，并在根容器被销毁前清空 `UIInput.Root`。

#### Scenario: 多面板各自命中
- **WHEN** 两个 Panel 层面板各有一个按钮且都显示
- **THEN** 在各自按钮区域点击时分别命中对应按钮，不被"最后创建面板"吞掉

#### Scenario: 构建后新增面板
- **WHEN** `Build` 之后 `Add` 一个新面板
- **THEN** 该面板立即初始化、挂到所属层，`Show` 后可见

#### Scenario: 层容器保证跨层顺序
- **WHEN** 构建后再向 Panel 层加入面板
- **THEN** 其原生父节点是 Panel 层容器，MUST NOT 压过 Popup/Tooltip 层
