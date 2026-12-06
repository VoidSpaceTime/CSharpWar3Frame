## ADDED Requirements

### Requirement: JIT 桥不依赖调试版运行时
随仓库分发的 `BridgeToJIT.dll` SHALL 为 Release 构建，MUST NOT 导入调试版 C/C++ 运行时（`VCRUNTIME140D.dll`、`ucrtbased.dll` 等），以便在未安装 Visual Studio 的机器上加载。

#### Scenario: 干净机器加载
- **WHEN** 目标机器未安装 VS 且只有可再发行运行时
- **THEN** `LoadLibraryA` 可加载 JIT 桥，载荷正常启动

#### Scenario: 分发产物校验
- **WHEN** 构建回归检查 `FrameBuild/Template/BridgeToJIT.dll`
- **THEN** 不包含调试版 CRT 名称且包含 `VCRUNTIME140.dll`
