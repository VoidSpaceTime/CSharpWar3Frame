# 实施总结：支持 Warcraft III 文本 `.mdl`（FormatVersion 800）

- 等级与复盘：`architecture` / `R3 Comprehensive`。用户于 2026-12-22 批准实施。
- 范围：`FastMDX` 文本 MDL 解析与转换、`FrameBuild` 资源转换、`ModelFormat` 输出和回归；不支持 Reforged 900+ 版本，不引入外部转换工具，不创建 Git commit。

## 改动

| 文件 | 改动 |
|---|---|
| `FastMDX/src/MdlTextReader.cs` | 新增 FormatVersion 800 文本 MDL 词法/语法解析，映射现有 `MDX`/对象结构，带文件位置诊断；解析 `Version`、`Model`、`Sequences`、`GlobalSequences`、`Textures`、`Materials`、`TextureAnims`、`Geoset`、`GeosetAnim`、节点/骨骼/附件/事件、粒子发射器 1/2、条带、相机、碰撞形状、灯光和 `PivotPoints`。 |
| `FastMDX/src/Objects/RibbonEmitter.cs` | 修正 `ColorTransform` 为 `Transform<Color>`、`TextureSlotTransform` 为 `Transform<uint>`，与二进制轨道字段匹配，支持文本颜色/槽位轨道。 |
| `FrameBuild/CommandManager/AssetsBuild.cs` | 文本 `.mdl` 转换为二进制 `.mdx` 后写入暂存，派生 `.mdx` 的 `pickPath`；原 `.mdl` 不改；复用贴图回退/项目优先规则；失败不写半成品。 |
| `ModelFormat/Program.cs` | 文本 `.mdl` 解析转换为 `_Format/.../<name>.mdx`，源文件不变；不支持版本明确失败且不创建输出目录。 |
| `Projects/Regression/TextMdlRegression.cs` | 增加富文本 MDL 解析→二进制 MDX→读回及错误诊断回归。 |
| `Projects/Regression/BuildResourceRegression.cs` | 更新构建与 ModelFormat 回归，覆盖文本 `.mdl` 成功转换、`.mdx` pickPath、源文件不变、非 800 诊断。 |

## 验证

- `dotnet build Projects/Regression/Regression.csproj -c Release`：退出 0。
- 全量 SDK 回归：**220/220** 通过（`build` 32、`correctness` 100、`existing` 14、`generator` 14、`integration` 6、`item-cost` 2、`item-ground` 9、`native-projection` 2、`runtime` 41）。
- 新增回归：`text-mdl-parses-to-readable-mdx`、`text-mdl-errors-are-explicit`，以及 `build` 组文本模型转换/ModelFormat 输出和错误用例。
- `openspec validate add-text-mdl-support --strict` 通过。

## 残留风险 / 未验证

- 首版只支持经典 `FormatVersion 800`；Reforged 900+、未知块或第三方非标准 MDL 明确失败。
- 转换后二进制结构与 SDK 读回已验证，但未在真实 War3 客户端验证转换模型的视觉/动画表现。
- 已处理文本 MDL 的贴图复制和 `pickPath` 规则，未验证真实多人平台或启动器打包后的客户端加载。
- 现有二进制 `.mdx`、二进制 `.mdl` 改名的旧路径保持回归通过。
