# 提案：支持 Warcraft III 文本 `.mdl`（FormatVersion 800）转换与接入

## 状态

- 状态：已实施并通过验证（2026-12-22 用户批准）
- 等级：`architecture`
- 复盘强度：`R3 Comprehensive`
- 提案日期：2026-12-22
- 实施门禁：用户明确批准前不修改实现代码

## Why

当前 `FrameBuild` 与 `ModelFormat` 对没有 `MDLX` 签名的自定义 `.mdl` 明确拒绝。项目需要使用文本 `.mdl` 作为模型源时，构建和模型格式化都会失败；而 Warcraft III 1.27 运行时/地图资源通常以二进制 `.mdx` 为可靠加载格式，直接透传文本 `.mdl` 并不可靠。

本提案新增一条受控路径：解析 War3 经典 FormatVersion 800 文本 MDL，转换为现有 `FastMDX.MDX` 内存模型并输出二进制 `.mdx`，再复用现有贴图复制、项目资源优先和 `pickPath` 规则。这样既能让文本 `.mdl` 进入资源构建，也能让 `ModelFormat` 真正生成客户端可加载的格式。

## What Changes

1. **FastMDX 文本 MDL 解析器（FormatVersion 800）**
   - 支持注释、空白、标识符、数值、字符串、块与数组的标准 MDL 文本语法。
   - 将 `Version`、`Model`、`Sequences`、`GlobalSequences`、`Textures`、`Materials`、`TextureAnimations`、`Geosets`、`GeosetAnimations`、节点（Bones/Helpers/Attachments/Events/Lights/Cameras/CollisionShapes）、`Pivots`、粒子/条带与 `EventObjects` 等现有 `MDX` 结构可表达的全部经典块映射到现有对象模型。
   - `FormatVersion` 不是 800、缺少 `Version` 块、非文本格式、语法错误或未支持块时，抛出带文件位置/块信息的明确错误，不生成半成品模型。
   - 文本解析产物可通过现有 `MDX.SaveTo` 写出，并能被现有二维/二进制 `MDX` 读取器重新读回。
2. **FrameBuild 资源接入**
   - `AnalysisFile`/`StageResource` 区分二进制 MDX（`MDLX` 头，包括改名为 `.mdl` 的二进制）与文本 `.mdl`。
   - 文本 `.mdl` 在暂存前转换为二进制 `.mdx`：源文件与源清单不改写；转换失败不复制半成品、不影响原有效产物。
   - 转换后的归档路径和自动派生的 `pickPath` 使用 `.mdx` 扩展名；贴图引用复用现有 `war3mapModel`/项目资源/公共资源根回退与显式项目资源优先规则。
   - 原生模型路径（如 `units/.../*.mdl`）继续作为引擎原生引用，不进行文本转换。
3. **ModelFormat 接入**
   - 输入文本 `.mdl` 时解析并转换，输出到 `_Format/<relative>/<name>.mdx`；贴图按现有逻辑复制并重写为本地文件名，源文本模型不被修改。
   - 输入二进制 `.mdx` 与二进制内容 `.mdl` 保持既有的输出扩展名与行为。
4. **回归与文档**
   - `Projects/Regression` 增加文本 MDL 解析、错误诊断、转换后被 `MDX` 读回、`FrameBuild` 资源暂存/pickPath/共享贴图以及 `ModelFormat` 输出 `.mdx` 的回归。
   - 更新 `reliable-build` 中「文本 MDL 必须被拒绝」的当前规约为「FormatVersion 800 文本 MDL 转换支持；不支持的版本/格式明确失败」。

## Capabilities

### New Capabilities

无（作为 `reliable-build` 的模型资源格式扩展）。

### Modified Capabilities

- `reliable-build`：资源转换与 ModelFormat 支持 FormatVersion 800 文本 `.mdl` 转换到 `.mdx`；明确失败语义和输出扩展名。

## Impact

- `FastMDX/`：新增文本 MDL 词法/语法解析与转换层，复用现有对象结构；不改二进制 MDX 读写语义和内存缓冲区记账。
- `FrameBuild/`：修改模型资源识别/暂存：文本 `.mdl` 转换、`.mdx` 归档路径与 `pickPath`、贴图复制复用既有规则；不影响其他资源类型或发布路径转义。
- `ModelFormat/`：文本 `.mdl` 转换并输出 `.mdx`；二进制输入行为保持。
- `War3Frame/`：不受影响；运行时仍按 ECS/Native 分层，不读取模型文件。
- `War3Frame.Generator/`、`CSharpWar3Frame/`：不受影响；无新系统、CLI 参数或配置键。
- `Projects/`：仅增加回归夹具/场景，不修改 demo/test 地图资源。
- `Vendor/`：不受影响；不引入新第三方转换工具或 DLL。

## 验收标准

1. 一个合法经典 FormatVersion 800 文本 `.mdl` 经 `FastMDX` 转换后能由现有 `MDX` 重新读取，关键结构（Model 信息、Sequences、Textures、Materials、Geosets、Bones/Helpers/Attachments、事件和粒子数据）在二进制中保持一致。
2. `AddModel("buff/text")` 或显式 `buff/text.mdl` 能生成归档 `war3mapModel/buff/text.mdx`，派生的 `pickPath` 指向 `.mdx`；共享贴图按既有回退规则复制，项目显式同路径贴图优先，源 `.mdl` 不被改写。
3. `ModelFormat` 处理文本 `.mdl` 目录时退出码 0，输出 `.mdx` 与本地贴图，源文件字节不变；输入损坏/非 800 文本 `.mdl` 返回非零并给出明确诊断，不产生半成品。
4. 二进制 `.mdx` 与改名为 `.mdl` 的二进制模型路径行为不回归。
5. `dotnet build`、全量 SDK 回归、`openspec validate add-text-mdl-support --strict` 通过。

## 风险与回滚

- 文本 MDL 语法和不同工具输出存在差异；首版仅支持与现有 `FastMDX` 二进制模型能力一致的 `FormatVersion 800`，更高版本/未知块明确拒绝，不做静默降级。
- 解析器代码量较大，必须拆分为词法器/语法树/对象填充与测试夹具，避免一次提交难以审查；采用严格错误位置验证，防止半成品进入暂存目录或 `_Format`。
- 转换生成 `.mdx` 后模型视觉需真实 War3/WE 软件验证；SDK 回归只证明结构与构建行为，不替代客户端画面确认。
- 回滚路径：保留二进制 MDX 原路径；若提案取消，恢复文本 MDL 明确拒绝诊断；不修改用户源文件或现有地图。

