# 设计：AOT schema 注册与启动链接入

## 1. 事实基线

### 1.1 客户端实测结论

| 路径 | 结果 | 证据 |
|---|---|---|
| JIT（`-b`） | 通过 | 游戏内 10 个场景 PASS，`handle ref: 1 -> 2 -> 1` |
| AOT（`-r`）载荷加载 | 通过 | 进入 `Bootstrap.AotMain` |
| AOT（`-r`）初始化 | 失败 | `InvalidOperationException: IComponent type not found: War3Frame.EffectBase` |

失败栈的确定性链路：

```text
Game.ECSInit()
  -> RegisterGeneratedSystems()
    -> new EffectNativeSystem()
      -> 基类 QuerySystem<EffectBase> 静态构造
        -> Friflo StructInfo<EffectBase>..cctor()
          -> SchemaTypeUtils.GetStructIndex(typeof(EffectBase))
             -> 抛 InvalidOperationException（AOT 下无类型索引）
```

诊断载荷已单独触发 `EffectNativeSystem` 的类构造并成功，排除该类型自身问题。

### 1.2 类型规模

`War3Frame/Src` 下 ECS 类型声明约 168 个：`IComponent` 134、`ITag` 21、`ILinkComponent` 11、`ILinkRelation` 2。手写注册清单不可维护，必须生成。

### 1.3 现有初始化顺序

```text
Game.Store（静态字段初始化器）
Game.Root = new TimedSystemRoot(Store)
RegisterGeneratedSystems()   // 72 个系统
```

`War3Init()` 独立存在，负责玩家、预置单位接管、事件桥、同步、UI 输入与主计时器，但无调用方。

## 2. A. AOT schema 注册

### 2.1 目标顺序

```text
[仅 AOT] 注册框架类型 -> 注册消费者类型 -> NativeAOT.Instance.InitSchema()
EntityStore 创建
TimedSystemRoot 创建
RegisterGeneratedSystems()
```

`InitSchema()` 必须先于任何 `QuerySystem<T>` 构造，因为失败点在 `StructInfo<T>` 的静态构造，而静态构造在首次使用该泛型时触发。

`EntityStore` 是否也必须后置，取决于 `InitSchema()` 是否在 Store 构造时读取 schema。仓库内 `EntityStore` 无接受 schema 的构造函数，因此保守处理：把 Store 创建移入 `ECSInit()`，排在 schema 之后。若客户端实测证明前序无影响，可回退为字段初始化器（见 §5 回滚）。

### 2.2 注册清单来源

新增增量生成器 `SchemaRegistrationGenerator`：

| 项 | 规则 |
|---|---|
| 发现 | 语法筛选 `struct`/`class` 声明，语义判定是否实现 `Friflo.Engine.ECS` 的 `IComponent` / `ITag` / `ILinkComponent` / `ILinkRelation` / `IScript` |
| 分类 | 按接口映射到 `RegisterComponent<T>` / `RegisterTag<T>` / `RegisterLinkRelation<T>` / `RegisterRelation<T,TKey>` / `RegisterScript<T>`；`ILinkComponent` 使用 `RegisterLinkRelation<T>` 还是 `RegisterComponent<T>` 需按 Friflo 语义确认，列入实施首项 |
| 排序 | 按完全限定类型名 `StringComparer.Ordinal` 排序，保证输出确定 |
| 跳过 | 泛型、`file` 局部、抽象类型；对无法确定的声明给定位诊断，不静默跳过 |
| 框架输出 | `Game.RegisterGeneratedSchema()` partial（与 `RegisterGeneratedSystems()` 同风格） |
| 消费者输出 | `War3Frame.Generated.ProjectSchemaRegistration.Register()`，由入口显式调用 |

不采用反射枚举：AOT 下 `Assembly.GetTypes()` 与裁剪后的类型集合不可靠，且会引入 trim 警告。

### 2.3 方案比较

| 方案 | 结论 |
|---|---|
| 手写静态清单 | 168 个类型且随开发增长，必然漏项；否 |
| 反射扫描已加载程序集 | AOT 下不可靠，且触发 trim；否 |
| 生成器输出清单 | 编译期确定、可诊断、与现有注册机制同构；采用 |
| 运行期按查询懒注册 | 注册必须早于 `StructInfo<T>` 静态构造，无法在首次使用时补；否 |

## 3. B. 启动链接入

### 3.1 目标顺序

```text
War3.EnableConsole()
ProjectSchemaRegistration.Register()  // 消费者类型：只注册，不创建 schema
Game.ECSInit()                        // 框架类型注册 -> CreateSchema（仅一次）-> Store -> Root -> 系统
ProjectTemplateRegistration.Initialize()
Game.War3Init()                       // B，本次未批准
```

消费者类型注册必须在 `ECSInit` 之前、任何消费者实体创建之前；当前 `test` 在模板注册后创建实体，顺序满足。

### 3.2 幂等与扩展点

- `War3Init()` 增加 `_war3Initialized` 守卫，二次调用抛 `InvalidOperationException`。
- 新增 `public static event Action<UpdateTick>? Tick;`，在主计时器内 `Root.Update` 之后触发；异常不吞，交由宿主暴露。
- `test` 的场景 `Update()` 从自建计时器迁到 `Game.Tick`。

### 3.3 计时器归属

现状 `War3Init` 的 lambda 在 `Root.Update` 后执行 `TimeSpan += TICK_RATE`，传入的 `UpdateTick` 使用递增前的 `TimeSpan`。入口自建计时器用的是各自累加的 `elapsed`。迁移后统一由 `War3Init` 提供时间，入口不得再建第二个驱动 `Root.Update` 的计时器，否则系统每 tick 推进两次。

### 3.4 回归宿主

`Projects/Regression/RuntimeRegression.cs` 只调用 `ECSInit()`，无 Jass VM，不进入 `War3Init`。该约束写入 spec，防止后续把 `War3Init` 加进 SDK 回归。

## 4. 验证策略

| 层 | 手段 | 覆盖 |
|---|---|---|
| 生成器 | `generator` 组新增断言：输出含全部框架类型、排序确定、消费者 registrar 存在 | A1、A2 |
| 运行时 | `runtime` 组断言 `ECSInit` 后 `Store` 非空、系统数量不变 | A3、A4 |
| 入口 | `integration` 组断言 demo/test 源码含 `War3Init()` 调用且不再自建 `Root.Update` 计时器 | B3 |
| 客户端 | `run test -b` / `run test -r` 实跑 | 全部 |

SDK 回归无法证明 AOT schema 生效（宿主为 JIT）。AOT 的最终判据只能是客户端实跑，因此 tasks 中该项标为阻塞归档。

## 5. 迁移与回滚

- A 与 B 无相互依赖，可分别实施与回滚。
- A 回滚：删除生成器与 `ECSInit` 中的 schema 分支，`Store` 恢复字段初始化器；JIT 行为完全不变。
- B 回滚：入口恢复自建计时器，移除 `Game.Tick`；`War3Init` 保持无调用方。
- 无数据迁移，无持久化结构变化。

## 6. 开放问题（实施时已确认）

1. `ILinkComponent` 的 AOT 注册必须走 `RegisterIndexedComponentEntity<T>()`，不是 `RegisterComponent<T>()`。实测：只注册普通组件时，`GetIncomingLinks<T>()` 抛 `Native AOT requires registration of IIndexedComponent ... type: War3Frame.Components.ItemOwner`。
2. `CreateSchema()` 全局只能调用一次，之后任何 `Register*` 都抛 `EntitySchema already created`。因此消费者侧只注册、框架侧统一收尾，且 `ECSInit` 用 `_schemaCreated` 防重入。
3. `InitSchema()` 不是公共 API；公共面是 `new NativeAOT()` + `Register*<T>()` + `CreateSchema()`。
4. `EntityStore` 是否必须先于 schema：实测 schema 完成后创建 Store 正常；`Game.Store` 改为惰性属性，AOT 首次访问发生在 schema 之后，JIT 测试仍可在未调 `ECSInit` 时使用。
