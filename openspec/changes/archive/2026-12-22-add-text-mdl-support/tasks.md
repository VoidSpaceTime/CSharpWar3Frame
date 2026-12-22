# Tasks

## 1. FastMDX 文本 MDL 解析

- [x] 1.1 新增文本 MDL 词法器/语法框架，支持注释、空白、字符串/标识符/数值/块/数组与带行列诊断。
- [x] 1.2 解析 `Version { FormatVersion 800 }`、`Model`、`Sequences`、`GlobalSequences` 与基础头部信息并填充 `MDX.Info`/`Sequences`/`GlobalSequences`/`Pivots`。
- [x] 1.3 解析 `Textures`、`Materials`、`TextureAnimations` 与 `Geosets`/`GeosetAnimations`，正确映射贴图 `Image`/`ReplaceableId` 及本地化输出所需字段。
- [x] 1.4 解析节点与对象块（Bone、Helper、Attachment、EventObject、Light、Camera、CollisionShape、ParticleEmitter/2、RibbonEmitter）及动画轨道到现有 MDX 对象。
- [x] 1.5 对未知块、非 800 版本、缺失必需字段、语法错误抛出带位置的明确诊断，禁止部分写出。

## 2. 构建与模型工具接入

- [x] 2.1 `FrameBuild` 的 `AnalysisFile`/`StageResource` 识别文本 `.mdl`，转换为二进制 `.mdx` 并生成 `.mdx` 归档路径与 `pickPath`；二进制/原生 `.mdl` 不回归。
- [x] 2.2 文本 `.mdl` 的贴图复制复用现有回退/项目显式优先规则，失败不复制半成品、不改源文件。
- [x] 2.3 `ModelFormat` 对文本 `.mdl` 输出 `_Format/.../<name>.mdx`，完成贴图本地化；单个坏模型返回非零且不产生半成品。
- [x] 2.4 更新 `reliable-build` spec 与相关文档，说明仅支持 FormatVersion 800 转换，其他版本明确失败。

## 3. 回归与验证

- [x] 3.1 `FastMDX` 回归：最小及代表性 FormatVersion 800 文本 MDL 解析→二进制 MDX→现有 `MDX` 读回，字段/贴图一致；损坏/不支持版本诊断。
- [x] 3.2 `FrameBuild` 回归：`AddModel` 文本 `.mdl` 产 `.mdx` pickPath、共享贴图复制、项目贴图优先、源文件不变、二进制 `.mdl` 兼容。
- [x] 3.3 `ModelFormat` 回归：文本 `.mdl` 输出 `.mdx` 与贴图、源文件不变、失败退出码；二进制输入不回归。
- [x] 3.4 `dotnet build Projects/Regression/Regression.csproj -c Release`、全量 SDK 回归、`openspec validate add-text-mdl-support --strict` 通过；记录真实打包/客户端未验证边界。
- [x] 3.5 写 summary 并归档；不创建 Git commit。

