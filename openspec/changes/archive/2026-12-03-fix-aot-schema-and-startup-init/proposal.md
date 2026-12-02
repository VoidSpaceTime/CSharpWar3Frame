# 提案：AOT schema 注册与启动链接入（fix-aot-schema-and-startup-init）

## 元信息

- **Change ID**：`fix-aot-schema-and-startup-init`
- **提案等级**：`full`（生成器输出 + 运行时初始化 + 入口契约 + AOT 发布）
- **复盘强度**：`R2 Targeted`
- **状态**：`待审核`
- **日期**：2026-12-02
- **目标一句话**：让 AOT 载荷能在真实 War3 中完成初始化，并让 `demo`/`test` 入口真正启动 `War3Init` 的玩家、事件桥与主计时器。
- **真实 War3 客户端验证**：需要。AOT 修复的最终判据只能在客户端取得。

## Why

2026-12-01 至 12-02 的真实客户端测试确认两个独立缺陷。

**A（AOT 初始化崩溃）**：JIT 路径在游戏内跑通（10 个场景 PASS，`handle ref: 1 -> 2 -> 1`）；AOT 载荷能加载并进入 `main`，但在 `Game.ECSInit()` 抛 `TypeInitializationException`。用最小诊断载荷在真实 War3 中取得完整内层异常：

```text
System.InvalidOperationException: IComponent type not found: War3Frame.EffectBase
   at Friflo.Engine.ECS.SchemaTypeUtils.GetStructIndex(Type type)
   at Friflo.Engine.ECS.StructInfo`1..cctor()
   at ... Friflo.Engine.ECS.Generic`1..cctor()
   at War3Frame.EffectNativeSystem..ctor()
   at War3Frame.Game.RegisterGeneratedSystems()
   at War3Frame.Game.ECSInit()
```

`EffectNativeSystem` 自身静态构造正常（已单独触发验证），失败点是 `StructInfo<EffectBase>`：Friflo 3.6.0 在 NativeAOT 下无法靠反射解析组件类型索引，要求启动期显式注册。仓库对 `CreateSchema` / `InitSchema` / `RegisterSchemaTypes` 零引用。

已确认的 3.6.0 API 面：`Friflo.Engine.ECS.NativeAOT.Instance` 单例，含 `RegisterComponent<T>`、`RegisterTag<T>`、`RegisterRelation<T,TKey>`、`RegisterLinkRelation<T>`、`RegisterScript<T>`、`AddType(Type, SchemaTypeKind)`、`InitSchema()`、`CreateSchema()`。

**B（启动链未接入）**：全仓 `War3Init` 只有定义，没有任何调用点。`Projects/demo/Program.cs`、`Projects/test/Program.cs`、`Projects/Regression/RuntimeRegression.cs` 都只调 `Game.ECSInit()`。后果是玩家实体未创建、阵营判断恒为 false、攻击事件桥与同步接收未注册、UI 输入未注册。SDK 回归因自行调用 `InitializePlayers` 而未暴露该缺陷。

## What Changes

### A. AOT schema 注册（生成器 + 运行时）

| 项 | 改动 |
|---|---|
| A1 | 新增生成器，扫描当前编译单元中实现 `IComponent` / `ITag` / `ILinkComponent` / `ILinkRelation` / `IScript` 的类型，产出确定顺序的注册清单 |
| A2 | 框架程序集生成 `Game.RegisterGeneratedSchema()` partial；消费者程序集生成 `War3Frame.Generated.ProjectSchemaRegistration.Register()` |
| A3 | `Game.ECSInit()` 在构造 `EntityStore` 与任何系统之前，于 `!RuntimeFeature.IsDynamicCodeSupported` 下调用注册清单与 `NativeAOT.Instance.InitSchema()` |
| A4 | `EntityStore` 由字段初始化器改为在 `ECSInit()` 内、schema 就绪后创建，避免静态字段先于 schema 求值 |

### B. 启动链接入（入口 + 扩展点）

| 项 | 改动 |
|---|---|
| B1 | `Game.War3Init()` 增加幂等守卫；重复调用抛 `InvalidOperationException`，不做静默二次初始化 |
| B2 | 新增每 tick 扩展点（如 `Game.Tick` 事件），由 `War3Init` 的主计时器在 `Root.Update` 之后触发，供项目注入场景逻辑 |
| B3 | `Projects/demo/Program.cs` 与 `Projects/test/Program.cs` 改为：`EnableConsole` → `ECSInit` → `ProjectTemplateRegistration.Initialize` → `War3Init`，删除各自手建的计时器 |
| B4 | `Projects/test` 的验证场景更新改挂到 B2 扩展点，保持原执行时机 |
| B5 | `Projects/Regression` 继续只调 `ECSInit`（无 Jass VM），不进入 `War3Init` |

## Non-Goals

- 不修 `fix-runtime-audit-defects` 的 R1–R5，也不动 Buff、空间索引、同步数值语义。
- 不实现 `fix-launcher-exit-code` 的真实启动验证（本机缺 `YDWEConfig.exe`）。
- 不改 `BridgeToJIT` 的 CRT 依赖（B2 项在 backlog 中仍待另立变更）。
- 不为消费者项目提供自动注册系统能力（`WFGEN004` 约束不变）。
- 不改变 `TimedSystemRoot` 的调度语义与系统 order。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 受影响：`initialization/ECSInit.cs`、`initialization/War3Init.cs`、新增 schema 注册 partial 与 `Game.Tick`；`Store` 创建时机后移。不改系统 order、不改 Native 分层 |
| `War3Frame.Generator/` | 受影响：新增一个增量生成器；现有 `SystemGenerator`、`UnitTemplateGenerator` 输出不变 |
| `FrameBuild/` | 不受影响：构建编排与 callback 契约不变；AOT 发布参数不变 |
| `CSharpWar3Frame/` | 不受影响：CLI 动词与参数不变 |
| `Projects/` | 受影响：`demo`、`test` 入口与计时器归属；`Regression` 仅新增 schema/生成器断言，不进入 `War3Init` |

## 验收标准

1. 先红：新增回归在未修复代码上失败，失败原因与缺陷一致。
   - A：生成器断言在现有代码上无输出（`RegisterGeneratedSchema` 不存在）。
   - B：入口断言在现有代码上找不到 `War3Init()` 调用。
2. `War3Frame`、`War3Frame.Generator`、`Projects/demo`、`Projects/test`、`Projects/Regression` Debug/Release 0 error，警告不增。
3. 全量 SDK 回归通过（8 组 110 项 + 本次新增项）；`integration` 组按现状另行说明。
4. **客户端（阻塞归档）**：`run test -r` 走完初始化，控制台无 `TypeInitializationException`；`handle ref: N -> N+1 -> N`（N ≥ 1）；玩家实体与攻击事件桥生效。
5. **客户端（阻塞归档）**：`run test -b` 与 `run test -r` 两种模式均能创建玩家、触发攻击事件。

## 风险与回滚

- **A3 的调用位置**：`InitSchema()` 是否必须在 `EntityStore` 构造前完成，目前依据 API 面推断，未在 AOT 下实测。若实测允许后置，A4 可回退为字段初始化器。
- **A2 的消费者注册**：消费者若在 `ECSInit` 之后才声明组件类型，注册清单已固定，需重新编译；属预期。
- **B1 幂等守卫**：把"重复初始化"从静默变为抛异常，属行为变化；仓库内无调用方依赖静默重复。
- **B2 新扩展点**：新增公共 API，若后续需要取消订阅语义需再评估。
- **回滚**：A、B 相互独立，按文件回滚；A 回滚后 JIT 不受影响，AOT 恢复为当前失败状态。

## 分级判定

- 影响范围：`War3Frame/`、`War3Frame.Generator/`、`Projects/` 三处。
- 风险等级：高（生成器输出契约 + 初始化顺序 + AOT 发布契约）。
- 可逆性：中（A、B 可独立回滚，但生成器输出属对外契约）。
- 是否跨项目：是。
- 是否改公共契约：是（新增 `Game.Tick`、`Game.RegisterGeneratedSchema`、消费者 `ProjectSchemaRegistration`）。
- 复盘强度：`R2 Targeted`，视角为「生成器输出正确性」与「AOT/初始化时序」。
