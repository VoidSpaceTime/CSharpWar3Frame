# 总结：修复显式平台构建属性丢失（B4）

把 `FastMDX.AllowUnsafeBlocks` 与 `War3Frame.IsAotCompatible` 移入各自已有的无条件属性组。仅调整项目配置；不改架构、输出目录、依赖、发布参数或运行时。

## 验证

- Windows，`dotnet --version` 为 `11.0.100`，目标框架保持 `net10.0`。
- 先红：`dotnet build FastMDX/FastMDX.csproj -c Release -p:Platform=x86` 报 14 条 `CS0227`。新增 `build/platform-independent-properties` 在旧配置上失败，12 个既有用例均通过；Debug/Release 的 x86、x64 都报告丢失的属性。
- R2 · 属性求值视角（通过）：用实际 `dotnet msbuild <项目> -p:Configuration=<配置> -p:Platform=<平台> -getProperty:<属性列表>` 比较前后。两个项目的目标属性在六种组合均开启，`PlatformTarget` 与 `OutputPath` 的求值逐项不变。
- R2 · 编译与回归视角（通过）：`dotnet build <项目> -c <配置> -p:Platform=<平台>` 覆盖两个项目、Debug/Release、AnyCPU/x86/x64，12/12 退出 0。回归宿主 Debug 和 Release 构建均为 0 errors，两套 `build` 组均为 13/13。
- `openspec validate fix-platform-build-properties --strict` 通过。

## 边界

War3Frame 构建仍有警告，本次不处理。不运行 War3/WE，不验证 NativeAOT 最终链接或其他平台客户端支持。
