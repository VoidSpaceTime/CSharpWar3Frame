# 设计：fix-run-pipeline-gaps

## 1. callback 契约（B1）

| 字段 | 识别 | 写出 |
|---|---|---|
| ModulePath | `string ModulePath = [^\r\n]*` | `string ModulePath = "<构建目录>"` |
| ModuleName | `string ModuleName = [^\r\n]*` | Release：`project.dll`；其他：`BridgeToJIT.dll` |
| IsNative | `\bbool(ean)? IsNative = [^\r\n]*` | `boolean IsNative = true/false` |

- `[^\r\n]*` 替代 `.*`：.NET 的 `.` 会匹配 `\r`，替换后 CRLF 文件的该行只剩 `\n`。
- 校验失败时逐项报告，例如 `callback 缺少 IsNative 声明，期望 "boolean IsNative = false"（<路径>）`。
- demo 只补两处（`IsNative` 声明与 `ExportFileFromMpq(...) and IsNative`），不复制 test 的调试打印。

## 2. WE 回同步（B3）

`.we` 由空文件改为 JSON：`{ "version": 1, "map": "<打包地图 SHA256>", "project": "<项目 w3x/ 摘要>" }`。项目摘要按相对路径排序，对每个文件的“路径 + SHA256”整体再求一次 SHA256。

| 地图（打包后） | 项目 `w3x/` | 动作 |
|---|---|---|
| 未变 | 任意 | 只删标记，不解包，不回写 |
| 已变 | 未变 | 解包、回写、删标记（当前行为） |
| 已变 | 已变 | 先复制项目 `w3x/` 到 `.temp/<project>.backup-<yyyyMMdd-HHmmss>/`，再解包、回写、删标记；日志给出备份路径 |
| 旧格式（空文件） | — | 按“已变 / 已变”处理 |

不选的方案：

- 冲突时拒绝回写：会中断 `run`，用户需要手动处理标记。
- 三方合并：地图二进制与 w2l 生成的 ini 没有可靠的合并语义。

标记写入时机不变（`WE()` 启动编辑器后）。摘要在 `PackWeW3xFile()` 之后计算，此时打包地图就是编辑器将打开的文件。

## 3. JIT 桥（B2）

用 VS MSBuild 构建 `BridgeToJIT.vcxproj`（`Configuration=Release; Platform=Win32`），输出到隔离目录，再复制进 `FrameBuild/Template/`。用 dumpbin 或回归里的导入表检查确认只依赖可再发行运行库。`BridgeEntry.cpp` 最后修改于 2026-09-06，Template DLL 于 2026-09-07 更新，替换只改变 CRT 依赖。

## 4. 平台属性（B4）

`AllowUnsafeBlocks`、`IsAotCompatible` 放进无条件 `PropertyGroup`。FastMDX 的 `PlatformTarget x64` 与 `OutputPath ./bin/` 保留：改动它们会改变 x86 宿主加载 FastMDX 的方式以及其他项目引用的产物路径，不在本变更范围内。
