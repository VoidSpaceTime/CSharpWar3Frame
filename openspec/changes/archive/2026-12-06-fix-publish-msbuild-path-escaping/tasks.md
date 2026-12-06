# 任务：fix-publish-msbuild-path-escaping

- [x] 隔离复现：原始目标路径与 `-o` 输出路径均可触发 `MSB1006`；两个参数都转义后，最小 SDK 项目在含分号或逗号的目录发布成功。
- [x] 用户于 2026-12-06 批准两处发布参数转义。
- [x] 试跑真实发布回归：旧实现报 `MSB1006`；只修两处参数后报 `CS2001`，两项代码试作与临时回归均已撤回。
- [x] 用户于 2026-12-06 批准新增的 `Compile Include` 修复范围。
- [x] 恢复真实发布回归（旧配置仍报 `MSB1006`），修正两个参数和生成源码的 `Compile Include`。
- [x] Debug/Release SDK 构建与 `build` 组通过；Release `integration` 通过；R2 两个视角已记录，未启动 War3。
- [x] 严格校验并写入总结；正式归档以 `openspec archive` 的结果为准。
