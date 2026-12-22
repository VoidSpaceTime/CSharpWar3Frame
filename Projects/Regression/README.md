# SDK 回归宿主

在仓库根目录使用 Windows、.NET 10 SDK 和 x86 .NET 10 运行时（`runtime` 组的句柄引用用例以 x86 子进程运行；War3 的 JIT 路径同样需要）执行，无需启动 War3 或 WE：

```powershell
dotnet build Projects/Regression/Regression.csproj -c Release
dotnet Projects/Regression/bin/Release/net10.0/War3Frame.Regression.dll
```

使用不在 PATH 中的 SDK 时，用该 `dotnet.exe` 的完整路径运行以上两条命令；子进程默认复用当前 SDK，也可用 `DOTNET_HOST_PATH` 指定。首次构建及发布需要还原 NuGet 包；`integration` 的 AOT 用例首次运行还会下载 ILCompiler 包（约 157 MB）。测试必须从仓库内的构建输出运行，以便读取实际源码。

宿主打印每个场景的 PASS/FAIL，并在任一失败或组名无匹配时返回非零。可在 DLL 路径后追加一个组名：

| 组名 | 验证范围 |
|---|---|
| `existing` | 直接复用 test/Scripts/Process 中带 `Initialize(JPlayer)` 的纯 ECS 场景（当前 14 个） |
| `runtime` | 调度、Once、Buff、属性 Store、阵营过滤、光环、装备、技能等级、同步身份、空间索引及默认注册；伤害后处理（吸血/反射/护盾）、远程攻击、弹道过期、单位复活与单位池、JassVM 参数槽、原生桥接补全；句柄引用 fastcall 转换桩（x86 子进程核对寄存器、栈参数与页保护，64 位进程拒绝执行） |
| `generator` | 实际 Roslyn 生成器与编译输出；框架/消费者、零模板、普通类与记录类模板、符号、字符串、诊断及顺序 |
| `native-projection` | 编译原样 Native 系统源码，以记录器替换原生函数，检查 ECS 投影和调用顺序 |
| `build` | 真实受控子进程（含工具进程树清理和启动器超时保留客户端）、构建失败注入、文件同步（含 WE 地图未变时的入包输入、显式缓存和刷新失败）、资源转换的实际 MSBuild 输入、模型缓冲区；关键属性在 Debug/Release × AnyCPU/x86/x64 下的实际 MSBuild 求值；特殊路径下的真实发布与缓存重建 |
| `integration` | 实际 CLI 退出码（读取与宿主同配置的 CLI 产物）、New 脚手架和 test 的 win-x86 JIT publish、以 Release 地图构建的 AOT 参数还原并编译 test（不含 ILC）、ModelFormat 非交互运行 |
| `item-ground` | 地面物品创建、拾取成功、同帧创建并拾取、超距与无空槽失败、地面直接挂载 |
| `item-cost` | 物品受控销毁请求、伴随技能安全删除 |
| `correctness` | 运行时缺陷回归（fix-runtime-correctness 与 fix-runtime-audit-defects）：走位施法 token 对齐与顶替、施法替换与打断冷却、死亡单位、伤害/治疗/复活生命、Buff 实例身份与叠层、Buff 型 DoT 结算、空间查询跳过已删实体、最终值为负时的资源下限与死亡、同步数值编解码跨语言区一致、效果来源被删后的无来源完成与跳过、技能贡献回收、效果管线结算与 Store、曲线弹道、周期计时、查询可重入、输入队列、同批拾取 |

`native-projection` 还测量预热后的静止特效 1,000 次更新，要求无重复原生调用和每轮托管分配。该结果只描述此受控场景，不代表游戏内所有特效路径均无分配。另含“附着目标在首次同步前被删除”场景，要求同轮其他特效照常获得句柄且创建与登记配对。

构建测试使用独立的 `War3Frame-regression-<随机值>` 临时目录，并在场景结束后清理。脚手架验证从当前框架和 demo 源码复制，排除 bin/obj 等缓存；test 和 ModelFormat 的集成构建会刷新各自的正常 bin/obj 输出。CLI 配置使用临时夹具，不修改用户的 appsettings.yml。没有启动游戏或编辑器。

此宿主不验证真实 War3 原生实现、客户端视觉、多人锁步、AOT 代码生成与链接（ILC）或 C++/CLI 宿主组合。相应 Native TODO 保留；这些结果不能替代客户端集成验证。

若另行执行真实客户端验证，`test` 地图会在控制台打印 `War3Frame client log:` 和本进程的 `war3frame-client-<PID>.log` 路径；多开时应按各自进程的路径采集，不再读取固定文件名。
