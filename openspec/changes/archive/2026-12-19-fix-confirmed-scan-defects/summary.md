# 实施总结：修复扫描确认的运行时与构建缺陷

- 等级与复盘：`full` / `R2 Targeted`。用户于 2026-12-19 批准；基线提交 `c21d85d`。
- 范围：不改游戏客户端、用户配置或 Vendor，不新增文本 MDL 解析器，不提交 Git commit。

## 修复

| 分区 | 结果 |
|---|---|
| 运行时 | 地面区域用施法者过滤阵营，中心保持固定；Aura 在覆盖期按非正时长持续存在，并按属性隔离同名 Buff。真实死亡触发 `OnDeath`；触发器击杀的事件只跨一轮交付，手工清理树不重放。法力范围为 `[0, max(0, final)]`。 |
| 生成器与样例 | 在无效的嵌套组件声明处给出 `WFGEN005`，不生成非法注册；分析器保持 AnyCPU。测试地图按 PID 区分日志、继续打印位置。 |
| 资源与发布 | 无扩展名解析保持实际模型路径；公共贴图进归档引用路径，显式项目资源优先；文本 `.mdl` 给出明确错误，保留二进制 MDX。冷缓存或无效 LNI 标记按完整输入重建；JIT 桥四文件必须同源且非空，只选 Release；解决方案各平台明确映射 Win32 桥。 |

## 复盘

- **运行时语义**：独立复审确认时长双向变号、同名不同属性和未安装 `TriggerSystem` 的手工系统树三项已闭合；分发与一次清理豁免分开，不让正常事件多活一轮。
- **构建与生成契约**：独立复核发现残缺缓存、零字节桥和同路径公共贴图覆盖，均采纳并补回归。最终 LNI 签名与仓库 w2l 的 `check_lni_mark.lua` 一致，涵盖空、截断、错误签名和缺入口脚本。

## 验证与边界

- 实施前运行时、资源、生成器和日志的新增回归先红；最终 `dotnet build Projects/Regression/Regression.csproj -c Release` 退出 0，`War3Frame.Regression.dll` 全量 **212/212**（新增 21 条），包括截断/错误签名缓存、显式贴图优先、独立死亡事件清理和真实 CLI 冷缓存用例。
- `eng/ci.ps1` 本地退出 0：`generator` 12/12、`correctness` 94/94、`build` 32/32。
- VS MSBuild：Debug/Release × Any CPU/x86/x64 **6/6**，各配置均包含 Win32 桥。独立 `dotnet publish` 保留 `Platform=x86`、完整 NativeAOT 链接退出 0。
- 临时副本中实际执行 `run test -b -c --noTest`、`run test -r -c --noTest`（保留 `Platform=x86`）：两种模式冷缓存均退出 0，JIT 热缓存及将 LNI 标记截成 8 字节后的重建也退出 0。`w2l lni` 解包确认 `Echo.mdx`（5,664 B）及其两张共享贴图（4,351 / 15,342 B）都在地图中，JIT/AOT callback 与各自载荷类型一致。此前另用真实本地桥产物验证 JIT 暂存的四件套哈希匹配 Release 而非 Debug。
- `openspec validate --all --strict` 在归档前 22/22；`git diff --check` 通过，本轮临时目录已清理，`Vendor` 和用户配置无改动。
- 未启动 War3/WE。地图成功打包和解包不等于客户端原生加载、视觉、多人锁步或真实多开验证；不另启客户端作为此轮归档前置条件。
