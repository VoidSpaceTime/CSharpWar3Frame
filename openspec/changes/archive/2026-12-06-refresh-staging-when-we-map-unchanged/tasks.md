# 任务：refresh-staging-when-we-map-unchanged

- [x] 隔离调用现有 `PrepareMap(false)`：项目 `v2`，有未变化的 WE 标记时第一次构建工作区仍为 `v1`，标记消失后的第二次才使用 `v2`。
- [x] 用户于 2026-12-06 批准。
- [x] 新增三项回归；旧实现首次非缓存仍使用 `(v1, false, true)`，缺少项目目录也没有停止发布；显式缓存不变。
- [x] 仅修正未保存分支的项目暂存刷新顺序，不改 WE 回写。
- [x] Debug/Release 构建及 `build` 回归通过，Release `integration` 通过；两个 R2 视角已汇总，未启动 War3 或 WE。
- [x] 严格校验并写总结；正式归档以 `openspec archive` 结果为准。
