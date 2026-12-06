# 设计：构建属性不再随平台丢失

## 修改边界

- `FastMDX.csproj` 把 `AllowUnsafeBlocks` 从两组 `AnyCPU` 条件移至已有全局属性组，保留其余条件及内容。
- `War3Frame.csproj` 把 `IsAotCompatible` 移至已有全局属性组，移除两个仅含此属性的条件组。通过求值核对 `EnableAotAnalyzer`，不重复声明该属性来绕过问题。
- 不把修复塞到单次构建命令或全仓共享配置；这两个属性分别属于各自项目。无依赖升级。回滚仅需还原两个项目文件与新增回归。

## 验证

1. 使用 `dotnet msbuild` 求值实际项目，不用 XML 字符串匹配代替求值。覆盖 `Configuration × Platform` 的六种组合；属性按不区分大小写的布尔值比较。
2. 使用 `dotnet build` 在相同配置与平台矩阵实编两个项目，记录退出码和关键诊断；比较已有 `PlatformTarget` 和输出路径是否变化。
3. 独立复核两个视角：属性配置是否真正生效、真实编译及 `build` 组是否通过。仅验证编译，不验证 War3 或 NativeAOT 最终链接。
