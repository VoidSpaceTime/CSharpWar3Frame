## MODIFIED Requirements

### Requirement: 有界客户端启动
multi N SHALL 表示额外启动 N 个客户端，N 为正，既有进程不改变循环进度。启动器（`YDWEConfig.exe -launchwar3`）的退出码 MUST NOT 单独作为启动失败判据；退出码为 0 或启动后出现新的客户端进程时 SHALL 视为成功，两者都不满足时 MUST 返回失败并停止后续启动。启动器非零退出码 SHALL 记录警告。

#### Scenario: 已有客户端或启动失败
- **WHEN** 已有游戏进程或某次启动失败
- **THEN** 启动请求数不超过 N，失败返回非零，不终止用户既有进程

#### Scenario: 启动器非零退出但客户端已启动
- **WHEN** 启动器退出码非 0，且启动后出现一个新的客户端进程
- **THEN** 该次启动计为成功，日志只记录警告，不因退出码返回失败
