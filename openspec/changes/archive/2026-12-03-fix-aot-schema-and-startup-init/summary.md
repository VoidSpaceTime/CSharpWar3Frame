# 总结：fix-aot-schema-and-startup-init（仅 A）

## 结论

AOT 初始化崩溃已修复并在真实 War3 中验证通过。启动链接入（B）未批准、未实施，`War3Init` 仍无调用方。

## 改动范围

| 文件 | 改动 |
|---|---|
| `War3Frame.Generator/SchemaRegistrationGenerator.cs` | 新增：扫描 `IComponent`/`ITag`/`ILinkComponent`/`ILinkRelation`/`IScript`，按 Ordinal 生成注册清单 |
| `War3Frame/initialization/ECSInit.cs` | AOT 分支注册 + `CreateSchema()`；`Store` 改惰性属性；`_schemaCreated` 防重入 |
| `Projects/demo/Program.cs` | `ECSInit` 前调用 `ProjectSchemaRegistration.Register()` |
| `Projects/test/Program.cs` | 同上 |
| `Projects/Regression/GeneratorRegression.cs` | 驱动加入新生成器；新增 `aot-schema-registration`；框架侧断言 `CreateSchema` 恰好一次 |

## 根因与修复

- 根因 1：Friflo 3.6.0 在 NativeAOT 下无法反射解析组件类型索引，`StructInfo<T>` 静态构造抛 `IComponent type not found`。
- 根因 2（修复后暴露）：`ILinkComponent` 必须用 `RegisterIndexedComponentEntity<T>()` 注册，否则 `GetIncomingLinks<T>()` 抛 `Native AOT requires registration of IIndexedComponent`。
- 约束：`CreateSchema()` 全局只能调用一次，之后任何 `Register*` 抛 `EntitySchema already created`。因此消费者只注册、框架统一创建，并加防重入。

## 验证

| 项 | 结果 |
|---|---|
| 构建 | `War3Frame`、`War3Frame.Generator`、`demo`、`test`、`Regression` 0 error；警告 198 → 184 |
| SDK 回归 | 8 组 111/111 通过（existing 14、runtime 40、generator 6、native-projection 2、build 9、item-ground 6、item-cost 2、correctness 32） |
| 生成覆盖 | 165 个唯一 ECS 类型全部注册（组件 131 / 标签 21 / 链接组件 11 / 链接关系 2 量级），输出确定 |
| 客户端 AOT | `ECSInit OK`、`templates OK`、10 个场景初始化 OK、900+ tick 无异常 |
| 客户端 JIT | `ECSInit OK`、`templates OK`、10 个场景初始化 OK、ticks 到 300；随后进程退出，无 `Exception` 日志、无 `.NET Runtime` 崩溃事件 |
| integration 组 | 未执行（含真实 publish） |

## 剩余风险

- JIT 客户端已通过初始化与场景断言，但运行约 13 秒后进程退出，无托管异常与系统崩溃事件，原因未定位（同期多次启动偶发 DirectX 初始化失败，疑似环境）。建议在稳定环境下再跑一次长时观察。
- 消费者若在 `ECSInit` 之后才调用 `ProjectSchemaRegistration.Register()`，会因 schema 已创建而抛异常；当前入口顺序正确，未加运行时诊断。
- 归档仍被 5.3 阻塞，5.3 依赖未批准的 B。
- `.temp/Build/test` 与 `.temp/Release/test` 的 `project.dll` 曾被诊断载荷替换；`Release` 已从 `.bak` 还原，`Build` 保留 JIT 诊断载荷，二者均为 gitignore 产物，下次 `run` 会覆盖。

## 未纳入

B 的攻击事件桥端到端验证、`fix-runtime-audit-defects` R1–R5、`BridgeToJIT` CRT 依赖。

## B（2026-12-02 第二批，用户批准后实施）

| 文件 | 改动 |
|---|---|
| `War3Frame/initialization/War3Init.cs` | 幂等守卫；新增 `Game.Tick` 事件，在 `Root.Update` 后触发 |
| `War3Frame/Src/Core/UI/UIInput.cs` | DzAPI 缺失时跳过 UI 输入注册并告警，不再中断初始化 |
| `Projects/demo/Program.cs` | 调用 `War3Init()`，删除自建计时器 |
| `Projects/test/Program.cs` | 调用 `War3Init()`，场景更新迁至 `Game.Tick`，删除自建计时器 |
| `Projects/Regression/StartupRegression.cs` | 新增：入口必须调用 `War3Init`、不得自建 `Root.Update`、回归宿主不得调用 `War3Init` |
| `openspec/.../specs/runtime-execution/spec.md` | 新增「可选原生能力缺失时降级」需求 |

验证：SDK 回归 112/112；客户端 AOT `War3Init OK`、`players=16`、DzAPI 缺失时降级生效。

未完成：攻击事件桥端到端按用户裁决缓办（2026-12-03），不计入归档阻塞。

## 客户端最终验证（2026-12-03）

| 模式 | 日志 |
|---|---|
| AOT + `obj` | `ECSInit OK`、10 场景 OK、`War3Init OK`、`players=16`、`nativeUnits=2`、生命 840、ticks > 1000 |
| JIT + `obj`（B 之后） | `ECSInit OK`、10 场景 OK、`War3Init OK`、`players=16`、`nativeUnits=2`、ticks 400+ |

两种模式在同一 `obj` 打包下行为一致。

## 打包模式对照（2026-12-03）

| 载荷 | 打包模式 | 结果 |
|---|---|---|
| JIT | `slk` | `CreateUnit` 返回 0，`nativeUnits=0` |
| JIT | `obj` | 正常：`nativeUnits=2`，生命 840 |
| AOT | `slk` | `CreateUnit` 返回 0，`nativeUnits=0` |
| AOT | `obj` | 正常：生命 840，ticks > 1000 |

结论：`hfoo` 不可创建由 `slk` 打包模式引起，与 AOT/JIT 运行时无关。`Run.cs` 在 Release 时固定用 `slk`，因此 **AOT 生产路径受影响**，已记入 `framework-design-decisions/backlog.md`。
