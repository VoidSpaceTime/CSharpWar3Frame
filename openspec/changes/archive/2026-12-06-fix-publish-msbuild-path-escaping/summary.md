# 总结：修复发布路径的 MSBuild 转义

`FrameBuild` 在 `dotnet publish` 的 `-o` 和 `CustomBeforeDirectoryBuildTargets` 两处转义字面 `%`、`;`、`,`。`assets.targets` 的 `Compile Include` 则转义完整的生成源码路径。项目资源源码、物理产物路径、callback、打包和启动行为不变。

## 证据与 R2 复核

| 视角 | 证据 | 结论 |
|---|---|---|
| 参数传递与文件路径 | 旧代码的 `build/publish-literal-paths` 在 `publish;comma,%3B` 上报 `MSB1006`；只转义发布参数后，实际导入的目标仍会拆分 `Compile Include`，报 `CS2001`。修复后，打包替身收到未编码的暂存目录，且最终字面目录含 `project.dll`。 | 通过 |
| 编译输入与复用缓存 | 回归实际执行 win-x86 JIT publish，并读取发布 DLL 元数据确认采用生成清单而非原源码。普通目录与含分号/逗号的项目根目录均通过；后者的暂存路径另含字面 `%3B`，缓存回归更换模型值以证明清单确实重生成。 | 通过 |

- Windows SDK `11.0.100`，项目继续面向 `net10.0`。
- `dotnet build Projects/Regression/Regression.csproj -c Debug` 和 `-c Release`：均退出 `0`。
- `dotnet Projects/Regression/bin/<配置>/net10.0/War3Frame.Regression.dll build`：Debug、Release 均 **14/14**。
- 同一 Release 回归宿主执行 `integration`：**5/5**（JIT 发布和 AOT 参数还原/编译，不含最终 AOT 链接）。

## 边界

- 生成目标绑定当次暂存目录，后续发布会重生成；不把已迁移的旧 `assets.targets` 当通用构建输入。
- 不覆盖 SDK 自身对项目根目录中某些字面百分号序列的还原问题。
- 升级 SDK 时需重跑字面路径回归，避免 SDK 若改变 `-o` 转义规则而引入双重转义。
- 未启动 War3 或 WE；特殊路径下未执行 AOT 最终链接或真实地图打包。
