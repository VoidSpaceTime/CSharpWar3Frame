using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Systems;

namespace War3Frame.Src.Systems;

/// <summary>
/// 同步发送刷新系统：每个 tick 检查到期的待发队列。
/// 同帧多次 Send 由队列合并为一条载荷；单 prefix 0.07s 内最多发送一次。
/// 仅把 Position 查询当作每 tick 的执行钩子，不读取实体数据。
/// </summary>
[SystemRegister(SystemKind.Immediate, 250)]
public class SyncFlushSystem : QuerySystem<Position>
{
    protected override void OnUpdate()
    {
        SyncHelper.FlushDue(Tick.time);
    }
}
