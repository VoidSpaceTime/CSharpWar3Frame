# 设计：支持 Warcraft III 文本 `.mdl`（FormatVersion 800）

## Context

`FastMDX.MDX` 已能读写经典二进制模型，`ModelFormat` 和 `FrameBuild` 都依赖它读取贴图引用并处理 `.mdx`/二进制 `.mdl`。现有代码在 `FastMDX/src/MDX.cs` 对没有 `MDLX` 头的 `.mdl` 明确拒绝；`ModelFormat` 与 `AssetsBuild` 也复用该拒绝结果。

Warcraft III 经典模型有文本 MDL 表示，格式版本与二进制 `MDX` 一一对应。仓库目标客户端为 1.27，现有 `FastMDX` 二进制的 `VERSION` 固定为 `800`，因此本提案首版只支持 `FormatVersion 800`，并输出二进制 `.mdx`，而不依赖游戏直接加载文本 `.mdl`。

## Goals / Non-Goals

**Goals:**

- 将经典文本 `.mdl` 解析为现有 `MDX` 对象，并用现有二进制写出；贴图引用可被现有 `FrameBuild`/`ModelFormat` 使用。
- 拒绝不支持版本、未知块、语法错误时给出明确文件/位置诊断，不产生半成品。
- 保持二进制 `.mdx`、二进制 `.mdl`、原生 `.mdl` 引用及现有资源路径/贴图优先级完全不变。

**Non-Goals:**

- 不实现 Reforged 格式版本 900/1000/1100/1800 的文本解析或重采样转换。
- 不承诺文本 `.mdl` 直接进入 War3 运行时；构建和 ModelFormat 产物改为二进制 `.mdx`。
- 不支持不完整/任意非 War3 的 `.mdl` 文本语法；不支持无 `Version` 头的通用 MDL。
- 不改变 `FastMDX` 二进制解析器、资源清单生成、地图打包或 CLI 参数。

## Decisions

### 1. 解析层位置与复用方式

在 `FastMDX/` 新增文本解析模块（例如 `TextMdlReader`）：
- 词法层识别空白与 `//` 注释、标识符、字符串（保留转义）、整数/浮点数、`{ } , :`、布尔/枚举标志及动画轨道标记。
- 语法层读取 `Version { FormatVersion 800, }` 与已知顶层块；每个块填充 `FastMDX.MDX` 现有字段（`Info`、`Sequences`、`Textures`、`Materials`、`Geosets`、`Nodes` 等），不另造平行模型结构。
- `MDX` 转换入口保持二进制读写现有 API 兼容；调用方按需选择 `TextMdlReader.Read(path)`，转换后使用 `SaveTo` 写出。
- 未知块、版本不是 800、缺少必需结构或数值越界时抛出带行列/块路径的 `InvalidDataException`，不继续生成文件。

### 2. FrameBuild 暂存流程

`AnalysisFile` 命中某个资源源时保持源路径/实际扩展名解析规则：
- 二进制 `MDL`/`MDX`（`MDLX` 头）走现有 `MDX` 路径。
- 文本 `.mdl`：在写入暂存前解析为 `MDX`；转换成功后才以 `.mdx` 扩展名复制/写出到 `WorkingBuildPath/resource/war3mapModel/...`，自动派生的 `pickPath` 指向对应的 `.mdx` 路径。
- 解析/写出失败时抛出可读错误，不复制模型、不留下部分目标；原 `.mdl` 源不修改。
- 贴图复制复用已解析得到的 `Textures`，沿用既有的模型目录→`war3mapModel` 父目录→项目 `w3x/resource`→公共资源根回退及项目显式贴图优先规则。

### 3. ModelFormat 输出

- 文本 `.mdl` 转换为 `MDX` 后复用现有贴图本地化/重命名流程，输出 `_Format/<relative>/<name>.mdx`（不再尝试给二进制模型写 `.mdl` 扩展名）。
- 二进制 `.mdx` 与改名为 `.mdl` 的二进制模型保持原有输出名/扩展名及行为。
- 单个模型失败保持当前“记录错误、继续处理其他文件、最终返回非零”的语义；文本解析失败不创建输出目录。

### 4. 方案比较

- **方案 A（推荐）内部文本→MDX 转换**：完全在仓内完成，产物为游戏可靠加载的二进制格式，行为可回归验证。成本是需实现 FormatVersion 800 的完整文本语法解析。
- **方案 B 文本 `.mdl` 原样复制并只解析贴图**：实现最小，但 War3 运行时是否可靠加载文本 `.mdl` 不确定，且 `ModelFormat` 无法生成可靠的二进制产物；不采用。
- **方案 C 调用外部第三方转换器**：需要引入/分发未受控工具及版本差异，失败边界和可重复构建不可控；不采用。

### 5. 分阶段实施建议

1. 词法器与 `Version`/`Model`/`Textures` 最小可读路径 + 诊断。
2. 补齐现有 `MDX` 字段对应的全部经典块（序列、材质、几何体、节点、动画轨道、粒子/条带、事件、相机、碰撞形状）。
3. `FrameBuild` 与 `ModelFormat` 接入、回归和真实资源端到端验证。

## Risks / Trade-offs

- 文本 MDL 的第三方位实现存在语法差异；通过格式版本/必需块校验和明确诊断来避免静默产出错误二进制，首版只承诺 FormatVersion 800。
- 解析器和二进制写入组合会放大内存/边界处理风险；需要确保每个数组长度与内层元素数量关系符合现有 `FastMDX` 对象写入要求，并加入往返读取测试。
- 客户端视觉/实际游戏加载仍需真实 War3 验证；SDK 回归只能验证二进制结构与构建产物。
- 若最终不实施，当前“文本 MDL 明确拒绝”的路径可原样保留，不影响已验证的二进制模型流程。
