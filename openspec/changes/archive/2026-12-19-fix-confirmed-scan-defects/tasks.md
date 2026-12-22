# Tasks

## 1. 运行时 Aura 与资源状态

- [x] 1.1 为地面区域设置来源 owner，调整 `AuraBinder` 的关系 owner/source 解析，保持区域中心使用自身 Position。
- [x] 1.2 让 Aura `duration <= 0` 在覆盖期间归一为永久，补时长变号和按实际 Buff 实例回收的回归。
- [x] 1.3 增加真实 `KillUnit` 的 `OnDeath` 回归，只允许 OnDeath 绕过死亡 owner 门禁。
- [x] 1.4 区分 TriggerSystem 的处理和 EventCleanupSystem 的单轮豁免，补下一轮交付、防重复消费与独立清理回归。
- [x] 1.5 修正 ManaSystem 的 `[0, max(0, final)]` 夹紧，并补负 final/负 regen 回归。

## 2. 生成器与测试入口

- [x] 2.1 Schema 生成器检查所有外层类型的泛型/file-local 限制，在声明处报告 `WFGEN005`。
- [x] 2.2 增加泛型外层组件的实际 Roslyn 编译回归，确认不生成非法 `Outer<T>.Component` 注册。
- [x] 2.3 将 `Projects/test` 客户端日志改为按进程隔离，补并发写入回归或源级契约检查。

## 3. 资源构建与模型契约

- [x] 3.1 让 `AnalysisFile` 的无扩展名解析尝试全部候选扩展，并保留命中的实际扩展名。
- [x] 3.2 修正 AssetManifest 对自定义模型的 `pickPath`，原生资源兼容既有 War3 `.mdl` 引用规则。
- [x] 3.3 让贴图复制沿 `war3mapModel` 父目录回退到资源根，补 Echo 模型/共享贴图夹具。
- [x] 3.4 对文本 `.mdl` 增加明确的 unsupported 诊断，ModelFormat 不再吞成通用 MDX 解析错误；补模型工具回归。

## 4. CLI、桥与平台

- [x] 4.1 让冷缓存 `BuildWorkspace` 在无历史目录时创建干净 staging，补 `run -c` 冷缓存真实临时夹具。
- [x] 4.2 JIT 桥选择改为 Release 优先、Template Release 回退，补 Debug/Release 同时存在时的选择回归。
- [x] 4.3 为 `.slnx` 配置 Debug/Release × Any CPU/x86/x64 到 Win32 的 Bridge 映射，使用 VS MSBuild 实测。
- [x] 4.4 固定 Generator 为 AnyCPU analyzer，带 `Platform=x86` 执行 AOT restore/build，确认无 `CS8034`。

## 5. 验证、总结与归档

- [x] 5.1 执行 `dotnet build Projects/Regression/Regression.csproj -c Release` 和全量回归（212/212）。
- [x] 5.2 执行 `openspec validate fix-confirmed-scan-defects --strict`。
- [x] 5.3 使用 VS MSBuild 验证 Debug/Release × 三平台解决方案，并执行真实临时 `run -b/-r/-c --noTest` 与 `w2l lni` 解包检查；NativeAOT 链接保留 `Platform=x86`。
- [x] 5.4 检查 `git diff --check`、工作树和 `%LOCALAPPDATA%/Temp/opencode` 临时目录，生成 `summary.md`。
- [x] 5.5 通过归档前验证门禁；随本任务完成执行 `openspec archive fix-confirmed-scan-defects --yes`，不创建 git commit。
