# 提案：修复扫描确认的运行时与构建缺陷

## 状态

- 状态：已实施并通过验证（2026-12-19 用户批准）
- 等级：`full`
- 复盘强度：`R2 Targeted`
- 提案日期：2026-12-19
- 实施门禁：用户明确批准前只创建提案，不修改实现代码

## Why

全仓只读扫描已在当前提交 `c21d85d` 上复现多个缺陷。现有 SDK 回归虽为 191/191，但没有覆盖这些真实入口：地面区域的敌对筛选、`KillUnit` 死亡入口、触发器在同一 tick 产生的死亡事件、负法力、泛型外层组件、并发客户端日志、共享模型贴图、无扩展名资源、冷缓存发布和解决方案平台映射。

这些问题分别会造成玩法效果静默失效、奖励/亡语丢失、AOT/消费项目编译失败、并发客户端初始化失败以及构建成功但地图资源缺失。需要把已复现路径纳入正式契约和回归，而不是继续依赖全量回归的间接覆盖。

## What Changes

### 批次 A：运行时语义

1. 地面区域继续以自身 `Position` 为中心，但使用来源施法者作为阵营关系 owner；不让 `EnemyAlive` 因空 owner 过滤掉所有目标。
2. `OnDeath` 允许在死亡事实上触发死者技能；其它被动仍禁止由已死亡 owner 触发。
3. 区分“触发已处理”和“本轮免清理”：动作在 `TriggerSystem` 中产生的死亡事件只跳过一次清理，让击杀奖励、亡语和触发器在下一轮各观察一次；没有触发器的系统树仍能独立清理普通事件。
4. Aura 的 `duration <= 0` 在成员仍被覆盖期间按永久运行时处理，离开且无其它覆盖者时删除；修正 Mana 当前值的双边界夹紧。

### 批次 B：生成器与客户端入口

1. Schema 生成器检查声明类型的所有外层类型，泛型/不可生成的嵌套声明在声明处报告 `WFGEN005`，不输出会引用未声明类型参数的代码。
2. `Projects/test` 的客户端日志按进程隔离，避免多开争用固定 `war3frame-client.log`。

### 批次 C：资源、CLI 与平台

1. 资源无扩展名解析尝试该类型全部候选扩展；自定义模型保持实际解析到的 `.mdx` 路径，不再被生成器强制改成不存在的 `.mdl`。
2. 模型贴图复制沿 `war3mapModel` 目录向资源根回退查找，支持模型引用 `war3mapTextures/...` 的公共贴图。
3. 自定义文本 `.mdl` 不再被当作二进制 MDX 解析；构建与 `ModelFormat` 给出明确“不支持文本 MDL，请使用 MDX/原生资源”的错误。原生 `units/.../*.mdl` 等路径继续按原生资源引用，不读取文件。
4. `run -c` 在没有历史构建目录时退回干净 staging，而不是直接失败。
5. JIT 发布只选择 `.build/Release` 桥或 `FrameBuild/Template` Release 桥，禁止优先复制 `.build/Debug` 桥。
6. `CSharpWar3Frame.slnx` 将 `Debug/Release × Any CPU/x86/x64` 映射到 C++ 桥的 `Win32` 配置；生成器项目强制保持 AnyCPU，避免 VS `vcvarsall x86` 的 `Platform` 环境变量将 Roslyn analyzer 编成 x86。

## Capabilities

### New Capabilities

无。

### Modified Capabilities

- `aura-domain`：地面区域使用来源 owner 进行阵营筛选；`duration <= 0` 的覆盖期语义明确为在范围内保持、离开时移除。
- `runtime-execution`：真实 `KillUnit` 触发 `OnDeath`；事件跨 tick 交付；Mana 当前值不得低于零。
- `trigger-engine`：动作产生的事件不得在产生 tick 的清理阶段丢失。
- `generated-registration`：Schema 生成器拒绝泛型外层类型，诊断必须在声明处出现。
- `reliable-build`：资源解析/贴图复制、冷缓存、JIT 桥来源、平台映射和 AOT analyzer 平台隔离遵守可执行契约。

## Impact

- `War3Frame/`：修改 `AuraBinder`、地面区域创建、被动触发、事件标记/清理、`ManaSystem`；增加对应组件/系统回归。此处是批次 A 的运行时真相与消费顺序。
- `War3Frame.Generator/`：修改 `SchemaRegistrationGenerator` 的外层类型校验，并补实际 Roslyn 编译回归；系统/模板生成器不改。
- `FrameBuild/`：修改资源解析与贴图根回退、模型输入错误、`BuildWorkspace` 冷缓存、JIT 桥选择；增加资源和临时 CLI 打包回归。
- `CSharpWar3Frame/`：不增加 CLI 参数；通过 `FrameBuild` 的现有 `run -b/-r/-c` 契约验证，CLI 入口仅随现有构建产物消费修复。
- `Projects/`：修改 `Projects/test/Program.cs` 日志路径；新增运行时/生成器/资源/发布回归，不修改 War3 地图资源和用户配置。
- `BridgeToJIT/`：不改 C++/CLI 代码；仅修正调用方选择 Release 产物，并用 VS `MSBuild` 验证 Win32 配置映射。
- `FastMDX/`、`ModelFormat/`：在模型文件入口统一诊断无 `MDLX` 签名的自定义 `.mdl`，不新增文本解析器，不改变二进制格式。
- `openspec/specs/`：按 capability 增加 delta，归档时由 `openspec archive` 合并；不把客户端未验证行为写成已验证事实。

## 验收标准

1. 现有 191 条 SDK 回归保持通过，并新增回归覆盖本提案列出的每条已复现路径。
2. 真实纯 ECS 探针中：地面敌方 Buff、真实 `KillUnit` 亡语、触发器击杀奖励、Mana 双边界均符合预期。
3. Schema 泛型外层消费者在声明处报告 `WFGEN005`，普通嵌套类型和既有生成输出不回归。
4. 临时资源夹具能复制共享贴图；无扩展名 `.mdx` 可解析；文本 `.mdl` 得到明确错误；源码 `Assets/*.cs` 不被改写。
5. 实际 CLI 临时夹具中，冷缓存 `-c` 成功回退干净构建，JIT/AOT 地图均成功打包并可由 `w2l lni` 解包；JIT callback 指向 Release 桥。
6. VS `MSBuild` 下 `Release|Any CPU/x86/x64` 均不再因 C++ 桥映射到不存在的平台而失败；带 `Platform=x86` 的 AOT payload 构建不再触发 `CS8034`。
7. `openspec validate --strict`、对应项目构建、回归宿主、平台构建和临时目录清理均通过。

## 风险与回滚

- 事件跨 tick 交付会使动作产生的事件从“同轮不可见”变为“下一轮可见”，这是修复丢事件所需的确定性边界；回归必须确认不会重复消费。
- 地面区域 owner 语义会影响阵营筛选和成员事件 source；保持中心仍取区域自身 Position，避免把区域错误改成跟随施法者。
- `.mdl` 处理本变更选择显式拒绝而不是引入文本解析器；若需要真正转换文本 MDL，另立变更，避免把 FastMDX 扩展和构建修复混在一起。
- JIT 桥改为 Release 优先可能暴露缺少 Release 构建产物的问题；Template Release 桥作为唯一受控回退，找不到完整文件时仍应失败并给出路径。
- 每个批次可独立回滚；不改用户地图、Vendor 文件或提交历史。
