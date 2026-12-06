# 总结：WE 地图未变时刷新非缓存暂存

`SyncW3xFile` 在 WE 地图摘要未变时依然跳过解包与回写。非缓存分支先从项目刷新暂存，成功后删除 `.we` 标记；显式缓存维持原状。地图已变和旧标记的处理未改。

## 验证与 R2 复核

| 视角 | 证据 | 结论 |
|---|---|---|
| 同步分支与失败边界 | 刷新走原有项目到暂存方向，位于删除标记前。移走必需的 `table` 后 `Run` 失败，编辑器地图哈希和 `.we` 内容不变，未调用发布或打包。显式缓存同时校验实际打包输入与共享暂存哈希均不变。 | 通过 |
| 打包输入 | `build/we-unchanged-map-refreshes-staging` 通过生产 `Run`，从 `obj` 的实际工作目录取数据。先红：预期 `(v2, true, false)`，旧代码得到 `(v1, false, true)`；修复后首次非缓存即得到 `v2`，反映新增和删除，项目文件和编辑器地图未被改写。 | 通过 |

- `dotnet build Projects/Regression/Regression.csproj -c Debug` / `-c Release`：均退出 `0`。
- `dotnet Projects/Regression/bin/<配置>/net10.0/War3Frame.Regression.dll build`：Debug、Release 各 **17/17**。
- 同一 Release 宿主 `integration`：**5/5**。

入包用例用替身记录实际输入，不运行真实打包器、War3 或 WE；暂存刷新失败不增加新的文件系统事务，保留标记供重试。
