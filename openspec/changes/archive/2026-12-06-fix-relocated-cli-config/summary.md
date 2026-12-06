`appsettings.yml` 的 `pwd`、`we`、`w3x2lni` 已指向迁移后的本机仓库，游戏与资源路径、启动逻辑及窗口设置未改。
`dotnet build CSharpWar3Frame/CSharpWar3FrameConsole.csproj -c Debug` 与 `-c Release` 均退出 `0`；两份产物配置哈希与源码一致，实际运行 CLI `--help` 均加载配置并退出 `0`。
确认配置可找到 `Vendor/we/bin/YDWEConfig.exe`，未启动 War3 或 WE；配置仍为本机绝对路径。
