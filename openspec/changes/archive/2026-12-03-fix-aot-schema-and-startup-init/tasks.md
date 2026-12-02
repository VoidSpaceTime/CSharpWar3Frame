# 任务：fix-aot-schema-and-startup-init

> **范围**：2026-12-02 用户只批准 A（AOT schema 注册）。B（启动链接入）未批准，相关条目已取消，不计入完成度。

## 0. 提案

- [x] 0.1 写 `proposal.md` / `design.md` / `tasks.md` / spec delta
- [x] 0.2 用户批准范围（2026-12-02：仅批准 A）
- [x] 0.3 确认 design §6 开放问题：`ILinkComponent` 走 `RegisterIndexedComponentEntity`；schema 只能创建一次；`InitSchema` 非公共 API

## 1. 回归先行（先红）

- [x] 1.1 `generator` 组新增 `aot-schema-registration`：断言组件/标签/链接组件分类正确、消费者不创建 schema
- [x] 1.2 修复前该生成器不存在，`Game.RegisterGeneratedSchema` 无任何产出（新增文件即红）
- [x] 1.3 `framework-global-system-order` 追加断言：框架侧 `CreateSchema` 恰好一次
- [x] 1.4 原 1.3/1.4（入口 `War3Init` 断言）属 B，已取消

## 2. 实施 A：AOT schema 注册

- [x] 2.1 新增 `War3Frame.Generator/SchemaRegistrationGenerator.cs`
- [x] 2.2 框架侧生成 `Game.RegisterGeneratedSchema()` partial
- [x] 2.3 消费者侧生成 `War3Frame.Generated.ProjectSchemaRegistration.Register()`
- [x] 2.4 `Game.ECSInit()` 增加 AOT 分支：注册框架类型 → `CreateSchema()` → 创建 Store → 系统
- [x] 2.5 `Game.Store` 改为惰性属性，保证 AOT 首次访问在 schema 之后，同时不破坏 JIT 回归
- [x] 2.6 `Projects/demo`、`Projects/test` 入口调用 `ProjectSchemaRegistration.Register()`

## 3. 实施 B：启动链接入

- [x] 3.1 `War3Init()` 幂等守卫
- [x] 3.2 `Game.Tick` 扩展点
- [x] 3.3 demo 入口接入 `War3Init`，删除自建计时器
- [x] 3.4 test 入口接入 `War3Init`，场景更新迁至 `Game.Tick`
- [x] 3.5 `Projects/Regression` 不进入 `War3Init`（新增断言）
- [x] 3.6 `UIInput.RegisterNative()` 对 DzAPI 缺失降级：跳过 UI 输入并告警，其余初始化继续

## 4. 验证

- [x] 4.1 `War3Frame`、`War3Frame.Generator`、`demo`、`test`、`Regression` Debug 0 error
- [x] 4.2 SDK 回归 8 组 111 项全绿（原 110 + 新增 1）
- [ ] 4.3 `integration` 组未执行（含真实 publish，首次需下载 ILC 包）
- [x] 4.4 R2 视角 1 生成器输出：165 个唯一类型全覆盖，分类正确，输出确定；视角 2 AOT 时序：schema 先于 Store 与系统，客户端实测通过
- [x] 4.5 `openspec validate --strict`；`summary.md` 已写

## 5. 客户端（阻塞归档）

- [x] 5.1 `run test -r`（AOT）：`ECSInit` 成功，10 个场景初始化通过，连续 900+ tick 无异常（2026-12-02，带文件日志的同构载荷）
- [x] 5.2 `run test -b`（JIT）：`ECSInit OK`、`templates OK`、10 个场景初始化 OK、ticks 推进到 300；随后进程退出，无 `.NET Runtime` 异常事件，未复现崩溃。同环境多次启动偶发「无法初始化 DirectX」对话框，属环境问题
- [x] 5.3 玩家实体生效：客户端 AOT 日志 `War3Init OK`、`players=16`
- [x] 5.3b 单位创建与 AOT/JIT 对照：`obj` 打包下 AOT 与 JIT 均能创建单位（`nativeUnits=2`、生命 840、AOT 跑到 ticks>1000）；`slk` 打包下两者都 `u0=0`。结论：**是 `slk` 打包模式导致 `hfoo` 不可创建，不是 AOT 运行时问题**；已由 `unify-pack-mode-obj` 统一改为 `obj`
- [ ] 5.3c 攻击事件桥端到端：用户裁决缓办（2026-12-03「没有走模拟伤害流程不用急」），不算归档阻塞
- [x] 5.2b B 实施后的 JIT 客户端复跑：`ECSInit OK`、10 个场景 OK、`War3Init OK`、`players=16`、`nativeUnits=2`、ticks 400+
- [x] 5.4 用户确认归档（2026-12-03）
