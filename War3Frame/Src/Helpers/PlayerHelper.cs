using Friflo.Engine.ECS;

namespace War3Frame;

/// <summary>
/// 玩家领域 Helper。持久状态（名称/颜色/联盟）写入 ECS 组件并打 Dirty，
/// Native 层消费 PlayerDirty 同步到 War3；静态数组仅为查询缓存镜像。
/// </summary>
public static class PlayerHelper
{
    private const int MaxPlayers = 16;

    private static PlayerNative[] _players = Array.Empty<PlayerNative>();

    /// <summary>
    /// 全部玩家的查询镜像（ECS 组件的值拷贝）。
    /// </summary>
    public static ReadOnlySpan<PlayerNative> Players => _players;

    /// <summary>
    /// 按索引取玩家镜像（ref 返回，调用方不得直接改字段绕过 Dirty）。
    /// </summary>
    public static ref PlayerNative GetPlayer(int index)
    {
        if ((uint)index >= (uint)_players.Length)
            throw new ArgumentOutOfRangeException(nameof(index), index,
                $"玩家索引超出范围 [0, {_players.Length})");

        return ref _players[index];
    }

    /// <summary>
    /// 初始化玩家镜像数组：为每个玩家实体挂载默认联盟状态组件。
    /// 只在游戏开始时调用一次；重复调用会重建联盟状态与 dirty 标记。
    /// </summary>
    public static void InitializePlayers(ref PlayerNative[] players)
        => InitializePlayers(ref players, null);

    /// <summary>使用可选的 Native 联盟快照初始化玩家；快照只写 ECS 位，不标记 dirty。</summary>
    internal static void InitializePlayers(ref PlayerNative[] players, byte[][]? initialAlliances)
    {
        GameContext.RequireSync();
        // 先整体校验，避免中途抛异常后把静态镜像写坏。
        foreach (var player in players)
        {
            if ((uint)player.index >= MaxPlayers)
                throw new ArgumentOutOfRangeException(nameof(players), player.index,
                    $"玩家索引超出范围 [0, {MaxPlayers})");
        }

        _players = players;

        // 玩家实体挂载联盟状态组件（ECS 真相）；有原生快照时以其为初值。
        foreach (var player in _players)
        {
            var state = PlayerAllianceState.Create(MaxPlayers);
            if (initialAlliances != null && player.index < initialAlliances.Length
                && initialAlliances[player.index] is { } snapshot)
            {
                Array.Copy(snapshot, state.bits, Math.Min(snapshot.Length, state.bits.Length));
            }
            state.bits[player.index] = PlayerAllianceState.AllianceBitBasic;
            player.getentity.AddComponent(state);
        }
    }

    /// <summary>
    /// 设置玩家名称：写 ECS PlayerNative 组件 + 镜像数组，并打 Name Dirty。
    /// </summary>
    public static void SetName(ref PlayerNative player, string name)
    {
        GameContext.RequireSync();
        ArgumentNullException.ThrowIfNull(name);
        // ECS 组件是真相：更新实体上的 PlayerNative，再同步数组镜像。
        player.name = name;
        player.getentity.AddComponent(player);
        _players[player.index] = player;

        MarkDirty(player, PlayerDirtyFlags.Name);
    }

    /// <summary>
    /// 设置玩家颜色：写 ECS PlayerNative 组件 + 镜像数组，并打 Color Dirty。
    /// </summary>
    public static void SetColor(ref PlayerNative player, int color)
    {
        GameContext.RequireSync();
        player.color = color;
        player.getentity.AddComponent(player);
        _players[player.index] = player;

        MarkDirty(player, PlayerDirtyFlags.Color);
    }

    /// <summary>
    /// 设置基础同盟（双向关系）：双向写联盟位并打 Alliance Dirty，查询由联盟位派生。
    /// </summary>
    public static void SetAlliance(PlayerNative playerA, PlayerNative playerB, bool allied)
    {
        GameContext.RequireSync();
        // 基础同盟是双向关系：A→B 与 B→A 都要写位并打 Dirty。
        SetAllianceBit(playerA, playerB, PlayerAllianceState.AllianceBitNeutral, false);
        SetAllianceBit(playerB, playerA, PlayerAllianceState.AllianceBitNeutral, false);
        SetAllianceBit(playerA, playerB, PlayerAllianceState.AllianceBitBasic, allied);
        SetAllianceBit(playerB, playerA, PlayerAllianceState.AllianceBitBasic, allied);
    }

    /// <summary>
    /// 设置共享视野（单向：A 授予 B 视野），不改变阵营关系。
    /// </summary>
    public static void SetVision(PlayerNative playerA, PlayerNative playerB, bool flag)
    {
        GameContext.RequireSync();
        // 视野/控制类关系不改变阵营关系，只同步联盟位（单向：A 授予 B 视野）。
        SetAllianceBit(playerA, playerB, PlayerAllianceState.AllianceBitVision, flag);
    }

    /// <summary>
    /// 设置共享控制权（单向：A 授予 B 控制），不改变阵营关系。
    /// </summary>
    public static void SetControl(PlayerNative playerA, PlayerNative playerB, bool flag)
    {
        GameContext.RequireSync();
        SetAllianceBit(playerA, playerB, PlayerAllianceState.AllianceBitControl, flag);
    }

    /// <summary>
    /// 设置完全控制权（单向：A 授予 B 完全控制），不改变阵营关系。
    /// </summary>
    public static void SetFullControl(PlayerNative playerA, PlayerNative playerB, bool flag)
    {
        GameContext.RequireSync();
        SetAllianceBit(playerA, playerB, PlayerAllianceState.AllianceBitFullControl, flag);
    }

    /// <summary>
    /// 设置中立关系（双向）：双向写中立位并打 Alliance Dirty。
    /// </summary>
    public static void SetNeutral(PlayerNative playerA, PlayerNative playerB, bool flag)
    {
        GameContext.RequireSync();
        SetAllianceBit(playerA, playerB, PlayerAllianceState.AllianceBitNeutral, flag);
        SetAllianceBit(playerB, playerA, PlayerAllianceState.AllianceBitNeutral, flag);
    }

    /// <summary>
    /// 查询两玩家阵营关系，直接从 ECS 联盟位派生。
    /// </summary>
    public static PlayerTeamState GetRelation(PlayerNative playerA, PlayerNative playerB)
    {
        // 不维护第二份可漂移的关系矩阵，也不读取原生 alliance。
        if (playerA.index == playerB.index) return PlayerTeamState.Allie;
        if (!playerA.getentity.IsNull && playerA.getentity.TryGetComponent<PlayerAllianceState>(out var alliance)
            && playerB.index >= 0 && playerB.index < alliance.bits.Length)
            return GetRelationFromBits(alliance.bits[playerB.index]);
        return PlayerTeamState.Enemy;
    }

    /// <summary>
    /// 判断两玩家是否为盟友。
    /// </summary>
    public static bool IsAlly(PlayerNative playerA, PlayerNative playerB)
    {
        return GetRelation(playerA, playerB) == PlayerTeamState.Allie;
    }

    /// <summary>
    /// 判断两玩家是否为敌对。
    /// </summary>
    public static bool IsEnemy(PlayerNative playerA, PlayerNative playerB)
    {
        return GetRelation(playerA, playerB) == PlayerTeamState.Enemy;
    }

    /// <summary>唯一联盟位解释规则，供领域查询与 Native 投影共同使用。</summary>
    public static PlayerTeamState GetRelationFromBits(byte bits)
        => (bits & PlayerAllianceState.AllianceBitNeutral) != 0 ? PlayerTeamState.Neutral
            : (bits & PlayerAllianceState.AllianceBitBasic) != 0 ? PlayerTeamState.Allie
            : PlayerTeamState.Enemy;

    /// <summary>
    /// 修改源玩家对目标玩家的单个联盟位，并标记目标待同步。
    /// 组件缺失时自动初始化，避免未初始化崩溃。
    /// </summary>
    private static void SetAllianceBit(PlayerNative source, PlayerNative target, int bit, bool enabled)
    {
        // 联盟位真相在 PlayerAllianceState 组件：读-改-写并标记目标待同步。
        // 用 TryGetComponent 避免未初始化时 GetComponent 抛异常（对齐 SyncAlliance 的容错）。
        if (!source.getentity.TryGetComponent<PlayerAllianceState>(out var state))
        {
            state = PlayerAllianceState.Create(MaxPlayers);
            source.getentity.AddComponent(state);
        }

        if ((uint)target.index >= (uint)state.bits.Length)
            throw new ArgumentOutOfRangeException(nameof(target), target.index,
                $"目标玩家索引超出范围 [0, {state.bits.Length})");

        ref var targetBits = ref state.bits[target.index];

        if (enabled)
        {
            targetBits |= (byte)bit;
        }
        else
        {
            targetBits &= (byte)~bit;
        }

        // 标记该目标为脏：Native 同步只处理被修改的目标，避免全量重放覆盖默认结盟。
        state.dirty[target.index] = 1;
        source.getentity.AddComponent(state);
        MarkDirty(source, PlayerDirtyFlags.Alliance);
    }

    /// <summary>
    /// 合并玩家 Dirty flags（按位 OR），等待 Native 层消费。
    /// </summary>
    private static void MarkDirty(PlayerNative player, PlayerDirtyFlags flag)
    {
        if (player.getentity.TryGetComponent<PlayerDirty>(out var dirty))
        {
            dirty.flags |= flag;
            player.getentity.AddComponent(dirty);
        }
        else
        {
            player.getentity.AddComponent(new PlayerDirty { flags = flag });
        }
    }
}
