# 总结：fix-we-marker-content-hash

## 结论

`.we` 标记改为内容摘要：地图自 WE 打开后未变化时只消费标记、不解包不回写；地图与项目都变时先备份项目 `w3x/` 再回写；旧格式标记按冲突处理。

## 改动

| 文件 | 改动 |
|---|---|
| `FrameBuild/Execution/ContentHasher.cs` | 新增：文件/目录 SHA256（按相对路径 Ordinal 排序，忽略时间戳） |
| `FrameBuild/Execution/WeMarker.cs` | 新增：`map=` / `project=` 两行标记，旧格式解析为 null |
| `FrameBuild/CommandManager/WE.cs` | 启动 WE 时写入两个摘要 |
| `FrameBuild/CommandManager/SyncW3xFile.cs` | 按摘要判定；冲突前备份到 `.temp/<project>.backup-<时间戳>/` |
| `Projects/Regression/BuildRegression.cs` | 新增 `we-marker-content-hash` |

## 回归

`we-marker-content-hash` 覆盖四种情况：

| 场景 | 期望 |
|---|---|
| 地图未变 | 不解包（0 次调用），标记被消费，项目不变 |
| 地图变、项目未变 | 解包 1 次，不产生备份 |
| 地图与项目都变 | 产生 1 个备份，备份内容为项目当前状态 |
| 旧格式标记 | 按冲突处理，产生备份 |

先红证据：未修复实现上 `unchanged map skips unpack` 失败（旧逻辑无条件解包）。

`build` 组 12/12。

## 剩余风险

- 备份目录不自动清理，长期使用会累积；日志给出路径。
- 摘要按内容计算，大目录首次回同步会有一次性 IO 开销。
- 不做三方合并，冲突只备份。
