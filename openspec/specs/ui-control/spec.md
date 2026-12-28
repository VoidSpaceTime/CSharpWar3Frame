# ui-control Specification

## Purpose
Godot 风格 UI 控件层：以 OOP 控件树、属性化控件、锚点布局、命中派发与容器/kit 提供控件能力，并通过 `DzSyncData` 提供 UI 输入到 ECS 请求的同步出口。

## Requirements

### Requirement: 控件树保持 OOP

系统 SHALL 用 `UIComponent` 父子树表达 UI 结构，子控件通过 `AddChild` 加入。控件 SHALL NOT 作为 ECS 实体或组件存在。可见性 SHALL 用 `Visible` 属性表达并级联到子树；父隐藏时子树 SHALL 不进入命中注册表。

#### Scenario: 父控件隐藏

- **WHEN** 父控件 `Visible = false`
- **THEN** 子树 `IsVisibleEffective` 全部为 false，且子控件不在命中注册表中

#### Scenario: 递归销毁

- **WHEN** 销毁父控件
- **THEN** 子控件先销毁，每个 Frame 只经 `FrameHelper.Destroy` 销毁一次

### Requirement: 锚点是位置真相

系统 SHALL 以屏幕比例矩形（`UIAnchor` 的锚点与尺寸）作为控件位置真相。系统 SHALL NOT 从 DzApi 回读 Frame 矩形。定位 SHALL 由 anchors/preset 与相对关系决定，并 SHALL 只由布局批算写入 `FrameHelper`；`AnchorResolved=false` 的控件 SHALL NOT 进入命中注册表。

#### Scenario: 相对链命中

- **WHEN** 控件通过相对关系锚到另一个已注册控件并完成批算
- **THEN** 命中使用换算后的子矩形，而不是未解析的偏移

#### Scenario: 参考控件移动

- **WHEN** 被依赖控件的位置改变
- **THEN** 该控件与其 `LowNodes` 传递闭包被标脏，并在下一次命中前按深度完成一次批算

#### Scenario: 窗口尺寸变化

- **WHEN** 窗口 resize 事件入队
- **THEN** 下一 tick 全量重算锚点，回调本身不修改控件树

### Requirement: 计算命中与单胜者派发

系统 SHALL 只注册一次全局鼠标、滚轮和移动事件。通用点击 SHALL NOT 使用 `DzFrameSetScript`。命中 SHALL 只遍历有效可见的交互注册表，并用 `CompareZ` 选择唯一胜者。

#### Scenario: 重叠控件

- **WHEN** 两个可见交互控件都包含鼠标点
- **THEN** 只有 `ZIndex` 更大的控件收到点击；`ZIndex` 相等时 `ControlId` 更大者胜出

#### Scenario: 指针捕获

- **WHEN** slider 已按下并捕获指针，随后鼠标移出其矩形
- **THEN** 移动和松开仍发给该 slider，直到松开

#### Scenario: 原生输入例外

- **WHEN** 控件是 EDITBOX 或 TEXTAREA
- **THEN** 它可以使用原生输入脚本，且不进入通用点击派发

### Requirement: 吞点击与层级分离

`ZIndex` SHALL 只决定 UI 派发胜者。`MouseFilter`（`Stop` / `Pass` / `Ignore`）SHALL 决定控件是否消费指针事件以及是否吞掉游戏世界点击。系统 SHALL NOT 暴露 `FrameSetPriority`。

#### Scenario: 面板空白处

- **WHEN** 已注册面板 `MouseFilter = Stop`，鼠标点落在其矩形内，且没有更高的已注册子控件包含该点
- **THEN** `WorldClickSwallowed` 为 true；本变更不断言单位选择系统已消费该标记

#### Scenario: 装饰文本

- **WHEN** 鼠标点只落在 `MouseFilter = Ignore` 的文本上
- **THEN** 不产生 UI 点击胜者，世界点击不被吞掉

#### Scenario: 阻挡面板上的非阻挡子控件

- **WHEN** 已注册子控件 `MouseFilter = Pass` 且位于已注册父面板 `MouseFilter = Stop` 的矩形内
- **THEN** 点击派发给 `CompareZ` 胜者，同时 `WorldClickSwallowed` 为 true

### Requirement: Frame 不进入句柄引用计数

War3 Frame 的创建与销毁 SHALL NOT 调用 `HandleHelper.HandleAdd` 或 `HandleHelper.HandleRemove`。

#### Scenario: 创建并销毁控件

- **WHEN** 控件完成创建并销毁
- **THEN** 该路径没有 Frame 的 `HandleAdd` 或 `HandleRemove`

### Requirement: 面板层序由创建期决定

系统 SHALL 用固定层桶 `UILayer` 表达面板层序，并按层序在创建期确定 `ZIndex`。层序 SHALL NOT 在运行期改变。系统 SHALL NOT 暴露运行期提升层级的方法（例如 `Raise`、`BringToFront`）。此为匹配 War3 原生 Frame 层序等于创建序且不可重排的约束，避免命中层与视觉层分叉。

#### Scenario: 按层创建

- **WHEN** 面板按 `UILayer` 顺序（背景 → 面板 → 弹窗 → 模态 → 提示）创建
- **THEN** 后创建层的 `ZIndex` 更大，`CompareZ` 选出的命中胜者等于视觉最上层

#### Scenario: 显隐不改变层序

- **WHEN** 运行期对面板反复 `Show(true)` / `Show(false)`
- **THEN** 控件 `ZIndex` 保持不变，重叠命中胜者不因显隐而改变

#### Scenario: 无运行期提层入口

- **WHEN** 检查 UI 公共 API
- **THEN** 不存在修改已有控件 `ZIndex` 的方法，`ZIndex` 保持 `private set`

### Requirement: 控件 API 属性化

系统 SHALL 用属性表达控件状态：`Position`、`Size`、`Alpha` 与文本控件的 `Text`。位置与 `Size` SHALL 使用屏幕比例，SHALL NOT 使用像素语义。`ZIndex` SHALL 只读，由创建期层序决定。控件 SHALL 通过 `AddChild` 加入父节点，构造 SHALL NOT 隐式挂树。`Alpha` 与 `Text` 的属性写入 SHALL 只更新控件状态并把所属上下文标记为需要投影，MUST NOT 在 setter 内直接调用原生 Frame setter；实际原生写入 SHALL 由下一次布局/异步 tick 投影完成，并仅在值相较已投影状态发生变化时调用原生。

#### Scenario: 属性写入即生效

- **WHEN** 设置控件的 `Position` / `Size` / `Alpha` 或文本控件的 `Text`
- **THEN** 控件状态或锚点被标记并在下一次批算投影到 Frame，调用方无需手写坐标换算

#### Scenario: 属性写入延迟调用原生

- **WHEN** 只修改 `Alpha` 或文本控件 `Text` 并检查 setter 路径
- **THEN** setter 只更新控件状态并排队，不直接调用原生 Frame setter；实际写入由下一次投影完成

#### Scenario: ZIndex 只读

- **WHEN** 检查 UI 公共 API
- **THEN** 不存在可写 `ZIndex` 的成员，层序只能由创建序决定

### Requirement: 控件级交互事件

命中胜者 SHALL 由输入层直接投递 C# 事件到控件，事件至少覆盖 `Pressed`、`DoublePressed`、`PointerEntered`、`PointerExited`、`Drag`。双击 SHALL 由输入层内建判定，调用方 SHALL NOT 自行实现双击窗口。命中 SHALL NOT 创建 ECS 实体。输入源 SHALL 只使用 War3/DzApi，SHALL NOT 引入 Win32 硬件输入。

#### Scenario: 点击直投

- **WHEN** 本地玩家点击某控件且它是命中胜者
- **THEN** 该控件的 `Pressed` 事件被调用，且本 tick 不产生任何 ECS 实体

#### Scenario: 内建双击

- **WHEN** 同一控件在双击窗口内收到两次按下
- **THEN** 触发一次 `DoublePressed`；超出窗口时只算两次单击

#### Scenario: 捕获期间不切换

- **WHEN** 控件已捕获指针
- **THEN** 移动与松开仍投递给捕获控件，其他控件不收到 `PointerEntered`

### Requirement: 容器自动布局

系统 SHALL 提供容器控件，由容器计算子控件矩形：`VBoxContainer`（竖排）、`HBoxContainer`（横排）、`CenterContainer`（居中）、`MarginContainer`（内边距）。容器 SHALL 在自身尺寸或子控件集合变化时重算子控件矩形；调用方 SHALL NOT 为容器子控件手写坐标。

#### Scenario: 横排子控件

- **WHEN** 向 `HBoxContainer` 连续 `AddChild` 三个子控件
- **THEN** 三者按横排顺序排布，位置由容器计算；容器尺寸变化后重算

#### Scenario: 内边距

- **WHEN** 子控件加入 `MarginContainer`
- **THEN** 子控件矩形在容器内缩进，四周保留配置的边距

### Requirement: kit 分组与幂等创建

系统 SHALL 用 `UIKit` 实例（非全局静态）分组管理面板：`Add` 记录层桶与注册序，`Build` 按 `(层序, 注册序)` 创建，创建后初始隐藏；同层先后由注册序固定。同名 key SHALL 幂等创建，重复获取返回同一实例。系统 SHALL NOT 依赖全局静态 UI 管理器。

#### Scenario: 按层创建

- **WHEN** 向 kit 注册不同层的面板后调用 `Build`
- **THEN** 创建序按层序，后创建层 `ZIndex` 更大

#### Scenario: 幂等获取

- **WHEN** 以相同 key 重复获取同一控件
- **THEN** 返回同一实例，不重复创建

#### Scenario: 显隐不改变层序

- **WHEN** 运行期反复显示/隐藏面板
- **THEN** 控件 `ZIndex` 不变，重叠命中胜者不变

### Requirement: UI 同步出口

需要同步的 UI 动作 SHALL 通过 `DzSyncData` 发送；接收 SHALL 由 `SyncHelper.Register` 的 prefix 处理器承担。处理器 SHALL 只写入 ECS 请求/状态，游戏逻辑 SHALL 由框架系统消费该请求，SHALL NOT 在同步回调中直接改写游戏状态。ECS 事件系统 `131/132` SHALL NOT 被改动，SHALL NOT 保留 UI 专用的 133/140 事件通道。

#### Scenario: 双击选择英雄同步

- **WHEN** 本地玩家双击某英雄头像
- **THEN** 发送同步数据，所有玩家在同步处理器中写入同一 ECS 请求，由框架系统消费，结果一致

#### Scenario: 无 UI 专用事件通道

- **WHEN** 检查 interval order 占用
- **THEN** 不存在 UI 专用的 133/140 事件系统，`UIEvent` 类型不参与命中派发

### Requirement: 无输入根时丢弃积压输入

输入派发根为空或已销毁时，系统 SHALL 仍然取出并丢弃本轮原始输入队列，MUST NOT 把积压输入留到之后设置的输入根上派发。

#### Scenario: 先有输入后有根

- **WHEN** 输入根为空时入队两次按下，随后设置输入根并再推进一次
- **THEN** 新根上的控件不收到这两次按下，也不触发双击

### Requirement: UI 原生事件按组独立探测
UI 输入 SHALL 对指针、移动、滚轮、窗口缩放与按键五组原生事件分别探测可用性；某组不可用时 MUST 只跳过该组并输出诊断，MUST NOT 因单组缺失放弃全部注册，也 MUST NOT 在未探测的情况下注册该组。客户端尺寸读取 SHALL 仅在 `DzGetClientWidth` 与 `DzGetClientHeight` 均可用时执行；任一缺失时保持当前默认值或上次值，MUST NOT 调用无效原生函数。指针、移动、滚轮与窗口缩放 SHALL 与按键一致，在 JASS trigger action 上下文中以真实 trigger + 字符串函数名版原生注册（`sync=false`）接入具名回调；MUST NOT 使用 `*ByCode` 注册路径。

#### Scenario: 原版客户端
- **WHEN** 客户端未注入 DzAPI，所有事件函数及客户端尺寸函数地址为 0
- **THEN** 全部事件组跳过，客户端尺寸保持默认值，输出诊断，`War3Init` 与主计时器照常启动

#### Scenario: 部分事件可用
- **WHEN** 指针、移动、滚轮、缩放可用而按键不可用
- **THEN** 前三组正常注册，按键组跳过并输出诊断

#### Scenario: 尺寸函数部分可用
- **WHEN** `DzGetClientWidth` 可用而 `DzGetClientHeight` 不可用
- **THEN** 不更新尺寸缓存，不调用无效函数，事件组探测继续

#### Scenario: 字符串函数名注册路径
- **WHEN** 客户端支持指针/移动/滚轮/缩放字符串函数名版注册
- **THEN** 在 trigger action 内以 `sync=false` 与具名 JASS 回调注册，真实鼠标与窗口缩放事件只入队等待 Async tick 派发

### Requirement: 按键事件默认不注册

按键事件 SHALL 默认关闭，仅在 `UIInput.EnableKeyEvents` 显式为 `true` 时启用；关闭时 MUST NOT 调用按键相关原生函数。开启后 SHALL 在 JASS trigger action 执行上下文中用真实 trigger 的字符串函数名版 `DzTriggerRegisterKeyEvent(trigger, key, status, false, funcName)` 为 94 键注册按下（`status=1`）与松开（`status=0`）回调，MUST NOT 使用 `DzTriggerRegisterKeyEventByCode`。原生回调 SHALL 仅在窗口激活、聊天框未打开且触发键码有效时读取键码与玩家并写入输入队列。所需原生函数缺失时 MUST 跳过按键注册并输出诊断。

#### Scenario: 默认配置

- **WHEN** 项目未设置 `EnableKeyEvents`
- **THEN** 不注册按键事件，不调用任何按键相关原生函数，鼠标与滚轮输入不受影响

#### Scenario: 显式开启

- **WHEN** 项目在初始化前设置 `EnableKeyEvents = true` 且所需原生函数可用
- **THEN** 在 trigger action 内以字符串函数名版 `DzTriggerRegisterKeyEvent` 注册 94 键按下/松开回调，不使用 `DzTriggerRegisterKeyEventByCode`

#### Scenario: 窗口失焦或聊天框打开

- **WHEN** 窗口未激活或聊天框打开时发生按键或松开
- **THEN** 回调不入队按键事件，恢复后不补发按下/松开

### Requirement: 命中只派发给非 Ignore 控件
`UILayout.Hit` 选择点击胜者时 SHALL 跳过 `MouseFilter.Ignore` 的控件；即使该控件仍在命中注册表中（`Interactive=true`），也 MUST NOT 成为胜者、MUST NOT 触发点击回调。`MouseFilter.Stop` 命中时 SHALL 吞掉世界点击；`Pass` 命中时 SHALL 派发但不单独吞世界点击。捕获中的控件优先于普通命中。

#### Scenario: Ignore 控件在指针下
- **WHEN** `Interactive=true` 但 `MouseFilter=Ignore` 的控件覆盖指针位置
- **THEN** 它不会成为命中胜者，点击派发给其它符合条件的控件或世界

#### Scenario: Stop 控件在指针下
- **WHEN** `MouseFilter=Stop` 的控件覆盖指针位置
- **THEN** 它成为胜者，且该次点击吞掉世界点击

### Requirement: 销毁控件清理指针状态
控件销毁时，输入系统 SHALL 清空仍指向它的捕获、悬停与双击候选引用，避免后续派发或公开查询读到已销毁对象。

#### Scenario: 拖拽中销毁
- **WHEN** 控件处于捕获状态时被销毁
- **THEN** `UIInput.Capture` 立即变为空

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

### Requirement: 命中与根容器按 UIContext 隔离
命中表与根容器 SHALL 归属 `UIContext`：控件通过 `AddChild` 从父节点继承上下文，切换上下文时 MUST 从旧命中集移除。`UIHitRegistry` SHALL 作为默认上下文的静态门面，行为与重构前一致。`UIKit` SHALL 支持指定上下文；`Build` SHALL 把根容器写入该上下文，且只有默认上下文才更新 `UIInput.Root`。同一进程存在多个上下文时，命中集合与命中结果 MUST NOT 互相影响。

#### Scenario: 两套 UI 并存
- **WHEN** 两个 `UIKit` 分别使用不同 `UIContext` 构建并显示面板
- **THEN** 各自命中表只包含自身控件，默认上下文保持为空

#### Scenario: 命中按控件所属上下文解析
- **WHEN** 用上下文 A 的根容器做命中查询
- **THEN** 只在上下文 A 的命中表中选胜者，不读取其它上下文

#### Scenario: 默认门面兼容
- **WHEN** 现有代码继续通过 `UIHitRegistry` 静态 API 操作
- **THEN** 行为与重构前一致

### Requirement: 输入派发状态按 UIContext 隔离
捕获、悬停与双击候选状态 SHALL 归属 `UIContext`。`UIInput.DispatchTo(root, input, time)` SHALL 以根容器所属上下文读写这些状态并派发事件；`CapturePointer` SHALL 写入控件所属上下文；控件销毁清理 MUST 只影响它所属的上下文。`UIInput.Capture` 与 `Pump` SHALL 继续以默认上下文为门面，行为与重构前一致。

#### Scenario: 两个上下文各自捕获
- **WHEN** 分别向两个上下文派发按下事件
- **THEN** 各自捕获自己的命中控件，互不覆盖

#### Scenario: 销毁只清所属上下文
- **WHEN** 上下文中正在捕获的控件被销毁
- **THEN** 只有该上下文的捕获被清空，其它上下文保持原状

#### Scenario: 默认门面兼容
- **WHEN** 现有代码使用 `UIInput.Capture` / `Pump`
- **THEN** 行为与重构前一致

### Requirement: 无脏状态不重复解析与投影
`UIContext` SHALL 记录布局脏状态；控件几何变化、结构增删、可见性变化与窗口 resize SHALL 标记该状态。`FlushLayout` 在上下文不脏时 MUST 直接返回，MUST NOT 遍历控件树或执行原生投影。脏状态下 `FlushLayout` SHALL 解析一次并清除脏标记；同一轮内多次调用 MUST NOT 重复解析。

#### Scenario: 无变化的重复刷新
- **WHEN** 控件树无几何或结构变化，连续调用两次 `FlushLayout`
- **THEN** 第二次不执行解析，诊断计数不增加

#### Scenario: 几何变化
- **WHEN** 修改控件 `Position` 或 `Size` 后再刷新
- **THEN** 布局解析执行一次，计数增加 1

#### Scenario: 窗口 resize
- **WHEN** 消费到 resize 事件
- **THEN** 上下文被标记为脏，下一次刷新执行解析

### Requirement: 布局只处理脏节点
布局刷新 SHALL 消费上下文维护的脏节点队列，MUST NOT 从根遍历整棵树来发现脏节点。几何变化 SHALL 把控件及其 LowNodes 依赖闭包入队；新增子树与窗口 resize SHALL 把整棵子树入队。队列 SHALL 去重，并在一次解析后清空。解析顺序 SHALL 保证父节点先于子节点。

#### Scenario: 单节点变更
- **WHEN** 只修改一个控件的 `Position` 或 `Size`
- **THEN** 下次刷新只处理该控件（及其依赖），诊断处理的节点数为 1

#### Scenario: 新增子树
- **WHEN** 通过 `AddChild` 加入一个带子节点的子树
- **THEN** 整棵子树进入队列并在下一次刷新解析

#### Scenario: 窗口 resize
- **WHEN** 消费到 resize 事件
- **THEN** 整棵树入队一次并解析

### Requirement: 容器按测量与排布两阶段决定子控件矩形
容器 SHALL 实现 `ILayout`：`Measure()` 返回子节点所需最小尺寸，`Arrange()` 按当前锚点矩形排布。`UIComponent` SHALL 提供 `MinSize`、`ExpandWidth`、`ExpandHeight`；布局测量 SHALL 使用当前尺寸与最小尺寸中的较大值。`UIBoxContainer` SHALL 先满足全部子节点的最小主轴尺寸与间距，再把剩余主轴空间均分给声明扩展的子控件；交叉轴 SHALL 填满容器。`CenterContainer` 与 `MarginContainer` SHALL 提供对应的测量与排布。

#### Scenario: 固定项与扩展项
- **WHEN** 竖排容器包含一个固定最小高度子项和一个 `ExpandHeight` 子项
- **THEN** 固定项保持最小高度，扩展项获得剩余高度，二者宽度都等于容器宽度

#### Scenario: 重复刷新稳定
- **WHEN** 同一容器连续刷新两次且无输入变化
- **THEN** 子控件矩形保持不变

### Requirement: UI 按 4:3 逻辑空间做自适应换算
系统 SHALL 提供 `UIAdaptive` 换算：以 `clientWidth/4 × clientHeight/3` 为 4:3 逻辑空间，把按比例设计的数值换算到当前客户区。客户区尺寸 SHALL 来自 `DzGetClientWidth` / `DzGetClientHeight`，并在原生注册与窗口 resize 时刷新。尺寸非有限或非正数时 MUST 回退到 4:3（换算为单位 1）。横向与纵向换算 SHALL 可逆。

#### Scenario: 16:9 客户区
- **WHEN** 客户区为 1600×900，调用 `ScaleX(0.1)` 与 `ScaleY(0.1)`
- **THEN** 横向结果为 0.075，纵向保持 0.1，且 `UnscaleX` 可还原 0.1

#### Scenario: 非法客户区
- **WHEN** 客户区宽高为 0 或非有限值
- **THEN** 换算退化为单位换算（输入原样返回）

#### Scenario: 窗口 resize
- **WHEN** 收到 resize 事件
- **THEN** 客户区尺寸刷新，后续换算使用新尺寸

### Requirement: 鼠标焦点按上下文管理
`UIContext` SHALL 维护当前焦点控件，并支持切换焦点：获得焦点的控件 `Focused=true`，失去焦点的控件 `Focused=false` 并触发 `FocusChanged`。销毁持有焦点的控件 MUST 清空该上下文焦点。`UIInput.PollFocus` SHALL 在原生环境用 `DzGetMouseFocus` 的句柄在命中表中查找控件并切换焦点；非原生环境为空操作。

#### Scenario: 上下文内切换焦点
- **WHEN** 依次把焦点给同一上下文里的两个控件
- **THEN** 前者失焦、后者获焦，事件按变化次数触发

#### Scenario: 销毁焦点控件
- **WHEN** 持有焦点的控件被销毁
- **THEN** 该上下文焦点为空

#### Scenario: 默认门面
- **WHEN** 使用默认上下文
- **THEN** 其它上下文的焦点状态不受影响

### Requirement: 控件挂入上下文时应用主题
`UIContext` SHALL 持有 `UITheme`；控件通过 `AddChild` 或 `SetContext` 挂入上下文时 SHALL 应用该主题。`UITheme` SHALL 提供文本颜色（ARGB）与可选字体文件/高度；默认主题 MUST 保持现有表现（白色文字、不指定字体）。控件显式设置颜色或字体后，主题 MUST NOT 覆盖该样式。

#### Scenario: 应用主题颜色
- **WHEN** 控件加入带自定义文本颜色的上下文
- **THEN** 文本控件应用主题颜色

#### Scenario: 显式覆盖
- **WHEN** 文本控件在加入上下文前已显式设置颜色
- **THEN** 主题不覆盖该颜色

#### Scenario: 默认主题
- **WHEN** 使用默认上下文与默认主题
- **THEN** 文本表现与重构前一致

### Requirement: 滚动容器按内容高度钳制偏移
`ScrollContainer` SHALL 按子节点最小高度纵向排布，并在内容高于容器时允许滚动。`Scroll` SHALL 钳制在 `[0, MaxScroll]`，写入后 SHALL 触发重新布局并更新子控件位置。滚轮事件 SHALL 按 `ScrollStep` 调整偏移。当前实现 MUST NOT 裁剪超出容器的内容，此限制 SHALL 在实现与文档中显式标明。

#### Scenario: 内容超出容器
- **WHEN** 子节点高度之和大于容器高度
- **THEN** `MaxScroll` 为两者之差，滚动后子控件位置按偏移上移

#### Scenario: 越界滚动
- **WHEN** 把 `Scroll` 设为超出 `MaxScroll` 的值
- **THEN** 偏移被钳制到 `MaxScroll`

#### Scenario: 不裁剪
- **WHEN** 子控件滚动到容器可视区之外
- **THEN** 控件仍然可见（当前实现不裁剪），由业务层决定是否接受该降级

### Requirement: 最小 UI 模板集与加载
项目 SHALL 提供最小 FDF 模板集，仅定义代码无法实现的帧行为：多行文本区 `WF_TEXTAREA` 及其滚动条。模板集 SHALL 通过 TOC 在地图内加载，加载 SHALL 在原生就绪后执行一次，重复调用幂等，非原生环境跳过，失败 MUST 只告警并允许控件退回默认模板。

#### Scenario: 非原生环境
- **WHEN** 在原生未就绪时调用模板加载
- **THEN** 不执行加载、不解锁模板状态、不报错

#### Scenario: 重复加载
- **WHEN** 原生就绪后多次调用加载
- **THEN** 只执行一次

### Requirement: 多行文本区使用模板创建
`UITextArea` SHALL 在原生环境按 `WF_TEXTAREA` 模板创建，换行、裁剪与滚动条由原生帧负责；非原生环境 SHALL 保留控件树行为。`ScrollContainer` 托管文本区时 SHALL 让文本区填满容器并禁用手动偏移。

#### Scenario: 托管文本区
- **WHEN** 调用 `ScrollContainer.AttachTextArea`
- **THEN** 文本区尺寸等于容器，`MaxScroll` 为 0

### Requirement: 基础文字与面板样式模板
最小模板集 SHALL 提供 `WF_TEXT`、`WF_TEXT_SMALL`、`WF_TEXT_TITLE` 与 `WF_PANEL`：文字模板定义固定字号、颜色与阴影；面板模板定义底板纹理与内边距。`UILoader` SHALL 暴露这些模板名常量。`UIText` 与 `UIFrame` SHALL 支持可选模板参数：传入时按模板创建，未传入时 MUST 保持原有创建路径。

#### Scenario: 按模板创建文字
- **WHEN** 以 `WF_TEXT` 模板创建 `UIText`
- **THEN** 原生环境使用模板创建，未传模板时退回原有 `CreateText`

#### Scenario: 非原生环境
- **WHEN** 原生未就绪时以模板参数创建控件
- **THEN** 控件仍可参与树与布局，句柄为空

### Requirement: 子控件原生父节点使用父控件 Handle

复合控件创建的子 Frame SHALL 以该复合控件自身的原生 `Handle` 作为原生父节点，MUST NOT 使用外层构造参数 `parent`；层宿主与根宿主仍 SHALL 挂到其上级原生节点。

#### Scenario: Tooltip 子文本父节点

- **WHEN** 创建 `UITooltip`
- **THEN** `Title` 与 `Description` 的原生父节点等于 Tooltip 的 `Handle`

#### Scenario: Button 与 Slot 图标父节点

- **WHEN** 创建 `UIButton` 或 `UISlot`
- **THEN** 子图标/计数文本的原生父节点等于所属复合控件的 `Handle`

### Requirement: UI 事件回调注册复用

同一 `(frame, eventId)` 的 Frame 事件注册 SHALL 复用同一原生派发入口：同模式重复注册 MUST 只更新当前回调而不重复调用原生注册；同步/异步模式变化时 SHALL 重新调用对应原生注册接口。`FrameHelper.Destroy(frame)` SHALL 清理该 frame 的回调绑定。

#### Scenario: 重复注册同一事件

- **WHEN** 对同一 frame 与 eventId 连续两次以相同模式调用 `FrameHelper.OnEvent`
- **THEN** 原生注册接口只调用一次，派发时执行最新回调

#### Scenario: 销毁清理

- **WHEN** 对 frame 调用 `FrameHelper.Destroy`
- **THEN** 该 frame 的回调绑定被移除，后续同 frame 注册会重新注册原生

### Requirement: 异步 tick 驱动 UI 脏投影

Async tick SHALL 在每个活动 `UIContext` 的根控件存在且原生就绪时调用一次根 `FlushLayout()`，使用本地 `AsyncTime`，即使本 tick 没有任何输入事件；同步主 tick MUST NOT 调用 UI 输入派发或 UI 投影。`FlushLayout` 无脏变化时 MUST 直接返回，不得调用原生 setter；输入派发前仍 SHALL 先执行一次布局刷新以保证命中测试使用最新布局。`Alpha` 与文本变化 SHALL 写入上下文脏状态，在下一次投影比较已投影状态后按需调用原生 setter；无变化时 MUST NOT 重复调用。

#### Scenario: 无输入属性变化

- **WHEN** 在没有鼠标/键盘输入的情况下修改控件 `Position`、`Size`、`Alpha` 或 `Text`
- **THEN** 下一 Async tick 原生投影恰好执行一次
- **AND** 后续无变化 Async tick 不调用任何原生 setter

#### Scenario: 主 tick 不碰 UI

- **WHEN** 同步主 tick 执行
- **THEN** 不调用 `UIInput.Pump` 或 `UIInput.ProjectAll`

#### Scenario: 输入前刷新

- **WHEN** 输入事件在 Async tick 交给 `UIInput.Pump`
- **THEN** 命中测试前先完成必要布局刷新

### Requirement: UI 输入批次异常隔离与事件时间

`UIInput.Pump` SHALL 在派发批次中的每条输入前重新确认派发根仍然存在且未销毁；根失效时 MUST 停止处理剩余批次而不抛异常。单条输入触发的事件回调抛出异常时 MUST 捕获并记录，不得穿透 Async tick，且 MUST 继续处理同批后续输入。松开路径无论 `Released` 或 `DragStop` 回调是否抛异常都 SHALL 清空指针捕获。每条原始输入 SHALL 记录事件发生的本地时间，双击判定 SHALL 按事件时间而非批处理时间计算，跨双击窗口的积压点击 MUST NOT 被误判为双击。

#### Scenario: 批次中销毁根本

- **WHEN** 某条输入的 `Pressed` 回调销毁当前派发根
- **THEN** 同批剩余输入不再访问已销毁根，`Pump` 不抛异常

#### Scenario: 回调抛出异常

- **WHEN** 某条输入的回调抛出异常，同批还有后续松开输入
- **THEN** 异常被记录，后续松开仍被派发，且捕获状态被清理

#### Scenario: 积压点击跨双击窗口

- **WHEN** 同一批输入中两次按下的事件时间相差超过 0.3 秒
- **THEN** 不触发 `DoublePressed`

### Requirement: 窗口 resize 标记全部活动 UIContext

窗口尺寸变化 SHALL 刷新客户区尺寸并标记所有活动 `UIContext` 的根，而非只标记默认根；没有默认上下文根时 SHALL 以 `UIInput.Root` 兜底标记。`UIInput.Pump` 的 resize 分支与 `UIInput.ProjectAll` 消费到的 resize 标记 MUST 使用同一全上下文刷新规则，且 resize 标记消费后 MUST NOT 重复触发解析。

#### Scenario: 多上下文 resize

- **WHEN** 两个独立 `UIContext` 都有活动根并消费到一次 resize 标记
- **THEN** 两个根都被标记并各完成一次布局解析，resize 标记被清除

#### Scenario: 仅非默认 kit 存在

- **WHEN** 只有非默认 `UIContext` 的根处于活动状态且收到 resize
- **THEN** 该活动根被刷新重算，不因默认上下文根为空而跳过

### Requirement: 键盘事件派发与轮询

`UIInput.Pump` SHALL 处理 `UIRawKind.KeyDown` 与 `UIRawKind.KeyUp`：仅本地玩家输入通过，非本地玩家 MUST 被丢弃。无派发根或根已销毁时 MUST 按现有规则丢弃按键输入，不积压到新根。单个按键事件回调抛出异常时 MUST 捕获并记录，且 MUST NOT 中断同批后续输入。按键回调在 Async tick 执行，MUST NOT 直接修改同步 `Game.Store`，同步意图 SHALL 经 `UISyncBridge` 或 `AsyncHelper` 提交。`UIInput` SHALL 提供默认上下文的静态 `KeyDown`/`KeyUp` 门面，并 SHALL 提供 `IsKeyDown` 轮询：仅在原生 `DzIsKeyDown` 可用时调用原生函数，否则返回 `false` 而不触发原生调用。

#### Scenario: 本地按键派发

- **WHEN** 队列中有一条本地玩家的 `KeyDown`，其键码为 `UIKey.A`
- **THEN** 根上下文的 `KeyDown` 事件收到键码 `A`、原键码 65、该玩家索引与事件时间

#### Scenario: 非本地玩家输入

- **WHEN** 队列中的按键事件玩家索引不是本地玩家
- **THEN** 不派发任何按键事件

#### Scenario: 回调异常隔离

- **WHEN** 一个 `KeyDown` 处理器抛出异常，同一批还有后续按键或鼠标输入
- **THEN** 异常被捕获并记录，后续输入仍被处理

#### Scenario: 原生轮询不可用

- **WHEN** `DzIsKeyDown` 地址为 0 时调用 `UIInput.IsKeyDown`
- **THEN** 返回 `false` 且不抛出异常、不调用无效原生函数
