# 设计：修复扫描确认的运行时与构建缺陷

## Context

当前仓库以 ECS 组件为运行时真相，事件由 `TriggerEventMarker` 标记并由 order 132 的 `EventCleanupSystem` 清理；地面区域和单位光环共用 `AuraBinder`；Source Generator 直接生成消费者 schema 注册代码；`run` 同时支持 JIT、AOT、缓存 staging 和真实 `w2l` 打包。

已有证据分为两类：

- 纯 ECS/编译器/资源夹具已独立复现，属于实现级确定问题。
- CLI JIT/AOT 已在隔离临时目录成功打包，冷缓存 `-c` 已在真实 CLI 失败；真实 War3 客户端加载、贴图显示和调试 CRT 缺失时的桥行为仍不在本变更的自动验证内。

## Goals / Non-Goals

**Goals:**

- 修复已确认的业务失效和构建失败，不改变现有 Native 分层。
- 保持事件只消费一次，并明确动作产生事件的下一 tick 交付边界。
- 让资源的“源文件、暂存文件、生成 pickPath”使用同一实际扩展名和路径。
- 让 CLI 在冷缓存、JIT、AOT、VS x86 环境下给出稳定可验证结果。

**Non-Goals:**

- 不启动 War3/WE，不承诺客户端视觉、多人锁步或真实原生 API 行为已验证。
- 不实现文本 `.mdl` 解析器，不引入新的模型格式库。
- 不修改 BridgeToJIT C++/CLI ABI，不改 NativeAOT 的 JassVM 互操作实现。
- 不把所有历史 nullable warning 顺带清理。

## Decisions

### 1. Aura owner 与中心解耦

地面区域写入 `AuraAnchor.owner = source.caster`，但 `followOwner = false`；`TryGetCenter` 继续使用区域自身 Position，关系筛选与事件 source 读取 owner。这样解决“阵营判断需要施法者”和“区域中心固定在目标地点”的冲突，不新增第二套筛选组件。

### 2. OnDeath 使用显式例外

共享被动入口增加只允许 `OnDeath` 使用的死亡事实路径，或者等价的 `allowDeadOwner` 参数；不把总入口改成允许死亡单位触发所有被动。这样保留“死亡 owner 不触发 OnHit/Periodic”等既有安全语义。

### 3. 事件处理状态而非调整全局 order

在 `TriggerEventMarker` 增加内部的分发与清理状态：

1. `TriggerSystem` 收集并处理 `processed == false` 的事件，同时把本批事件标为已处理；
2. 动作执行完毕后标记未进入本轮快照的事件，豁免同轮清理一次；
3. `EventCleanupSystem` 只跳过一次被豁免事件，其余事件照常删除，不要求手工系统树安装 TriggerSystem；
4. 新事件下一 tick 先被各 order 监听者观察，再被 TriggerSystem 处理并清理。

这里的“下一 tick”指默认事件系统组的下一次调度，不等同于紧接着的 0.01s 客户端主 tick。不把 TriggerSystem 整体前移，也不让 cleanup 猜测创建时间，避免破坏现有监听顺序。

### 4. Aura duration 的运行时归一化

Aura 刷新时将解析结果 `<= 0` 归一为 `Duration.remaining = -1`，对已存在的限时实例同样生效。离开时按 `(buffId, attrTypeId)` 查找覆盖和实例：解析为非正则删除，正值保留已有倒计时，若此前为永久则启动倒计时。不同属性上的同名 Buff 不互相遮挡回收。

### 5. 资源解析保留实际扩展名

无扩展名输入按配置候选扩展逐个尝试；自定义资源的生成 `pickPath` 使用实际命中的 `asset.pickPath`。原生路径可以继续生成 War3 约定的 `.mdl` 引用，但不能让自定义 `.mdx` 的复制产物与代码引用分离。

贴图查找先查模型所在目录，再沿父目录查找 `war3mapModel`，将公共贴图按模型引用的相对路径复制到 resource 根下。无扩展名模型先尝试 `.mdx` 再尝试 `.mdl`；显式自定义 `.mdl` 没有二进制 `MDLX` 签名时，在 FastMDX 文件入口统一拒绝，不进入二进制解析，不影响保留为 `.mdl` 的原生路径或二进制模型。

### 6. 发布环境隔离

- `BuildWorkspace` 只有在已发布缓存可用时才复制；未命中则创建空 staging，输入同步、资源准备和打包均按非缓存路径进行。仅跳过复制但仍跳过输入准备并不能修复冷缓存。
- JIT 只选 `.build/Release` 的完整桥文件集，缺失时回退 Template；不再读取 `.build/Debug`。
- `BridgeToJIT.vcxproj` 仍只提供 Win32；在 `.slnx` 中把所有 C# 解决方案平台映射到 Win32，而不是让 MSBuild 推断为不存在的 x64。
- 生成器作为 AnyCPU analyzer 固定 `Platform/PlatformTarget`，使外部 `vcvarsall x86` 不污染 Roslyn analyzer 构建；通过带 `Platform=x86` 的 AOT 回归证明。

## Risks / Trade-offs

- 事件新增 processed 字段会改变公共组件布局，但不改变事件业务字段；必须同步更新 schema 生成与回归。
- 事件动作的结果延迟一 tick，可能影响依赖同帧顺序的自定义规则；这是当前事件清理导致“永远看不到”的必要修复，正式写入 trigger 规约。
- 资源 `.mdx` pickPath 行为会修正已有错误，但依赖显式 `.mdl` 的自定义模型将获得更早、更明确的失败；真正支持文本 MDL 需独立设计。
- Release 桥选择依赖完整四件套；缺失时失败优于静默携带 Debug CRT。
