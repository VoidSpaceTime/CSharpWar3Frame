using System;
using System.Collections.Generic;
using Friflo.Engine.ECS;
using War3Frame;
using War3Frame.Components;
using War3Frame.Helpers;
using War3Frame.Src.Components;
using War3Frame.TemplateInit;

namespace War3Frame.Scripts.Process;

/// <summary>
/// 双客户端联机同步探针：本地按 A 发送 key 消息；按 1..5 发送 move/cast/damage/item/ui 动作消息，
/// 各客户端在同步 tick 执行同一动作并输出状态日志与摘要，用于真实 LAN 双端比对。
/// </summary>
public static class MultiplayerProbeScenario
{
    private const string Prefix = "mpv";
    private static readonly List<string> Received = [];
    private static int _sendSequence;
    private static UIComponent? _root;

    private static Entity _hero;
    private static Entity _target;
    private static Entity _ability;
    private static Entity _item;
    private static UIText? _uiText;
    private static string _uiValue = "none";
    private static bool _setupReady;
    private static string _lastState = string.Empty;
    private static bool _soakActive;
    private static int _soakStep;
    private static float _soakNextAt;
    private const int SoakSteps = 60;

    /// <summary>在 War3Init 前注册同步处理器并开启事件驱动键盘。</summary>
    public static void Register(JPlayer player)
    {
        _ = player;
        if (!UnitTemplate.HasTemplate("mpv_unit"))
            UnitTemplate.Register("mpv_unit", new ProbeUnitTemplate());
        UIInput.EnableKeyEvents = true;
        UIInput.KeyDown += OnKeyDown;
        UISyncBridge.Consume(Prefix, OnSyncReceived);
        Game.Tick += OnTick;
    }

    /// <summary>War3Init 后挂根控件、创建探针单位/技能/物品并开始输出状态。</summary>
    public static void AttachRoot()
    {
        _root = new UIFrame(0);
        _root.Size = new UIVec(1f, 1f);
        _root.Position = new UIVec(0.5f, 0.5f);
        _uiText = new UIText(0, "none");
        _uiText.Size = new UIVec(0.1f, 0.05f);
        _uiText.Position = new UIVec(0.1f, 0.1f);
        _root.AddChild(_uiText);
        _root.FlushLayout();
        UIInput.Root = _root;

        // 远离垂直切片单位的坐标，避免碰撞与施法范围互相干扰。
        _hero = UnitHelper.CreateUnit("mpv_unit", JassApi.Player(0), 600f, 900f);
        _target = UnitHelper.CreateUnit("mpv_unit", JassApi.Player(1), 1700f, 600f);
        AttributeHelper.SetCurrent(_hero, AttributeHelper.Health, 300f);

        var p0 = PlayerHelper.GetPlayer(0);
        var p1 = PlayerHelper.GetPlayer(1);
        PlayerHelper.SetAlliance(p0, p1, false);
        PlayerHelper.SetNeutral(p0, p1, false);

        _ability = AbilityHelper.CreateAbility("mpv_cast", 1, null, Game.Store);
        AbilitySpecBuilder.Create("mpv_cast")
            .Name("探针技能")
            .TargetType(AbilityTargetType.Point)
            .BaseValue(AbilityHelper.Range, 9999f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(0.05f)
            .Backswing(0f)
            .Channel(0.1f, 0.05f)
            .OnEffect(e => e
                .Area(TargetFilter.EnemyAlive, radius: AbilityValue.Constant(120f))
                .Damage(AbilityValue.Constant(50f), DamageType.Magical, DamageSrc.Skill))
            .BuildTo(_ability, 1);
        AbilitySlotHelper.AttachAbilityToSlot(_hero, _ability, 0);

        _item = Game.Store.CreateEntity();
        ItemSpecBuilder.Create("mpv_charm")
            .Name("探针护符")
            .Stack(1, 1)
            .Usable(consumable: false)
            .UseAbility(e => e.Heal(AbilityValue.Constant(60f)))
            .BuildTo(_item);
        ItemHelper.EquipToUnit(_item, _hero, 0);

        Console.WriteLine($"MPV-ACTIVE pid={Environment.ProcessId} active={UISyncBridge.IsPrefixRegistered(Prefix)}");
    }

    private static void OnKeyDown(UIKeyEvent keyEvent)
    {
        if (keyEvent.Key == UIKey.D0)
        {
            if (!_soakActive)
            {
                _soakActive = true;
                _soakStep = 0;
                _soakNextAt = 0f;
                Console.WriteLine($"SOAK-START pid={Environment.ProcessId} t={Game.TimeSpan:F2}");
            }
            return;
        }

        var action = keyEvent.Key switch
        {
            UIKey.A => "key",
            UIKey.D1 => "move",
            UIKey.D2 => "cast",
            UIKey.D3 => "damage",
            UIKey.D4 => "item",
            UIKey.D5 => "ui",
            _ => null
        };
        if (action is null)
            return;

        SendAction(action);
    }

    /// <summary>按当前本地玩家与递增序号发送一条探针动作消息。</summary>
    private static void SendAction(string action)
    {
        var localPlayer = JassApi.GetPlayerId(JassApi.GetLocalPlayer());
        var sequence = ++_sendSequence;
        var data = SyncHelper.Encode(action, SyncHelper.EncodeInt(localPlayer), SyncHelper.EncodeInt(sequence));
        Console.WriteLine($"MPV-SEND pid={Environment.ProcessId} player={localPlayer} seq={sequence} data={data}");
        UISyncBridge.Send(Prefix, data);
    }

    /// <summary>长时锁步 soak：每秒发送一次动作，覆盖 cast/item/ui 同步与状态推进。</summary>
    private static void UpdateSoak()
    {
        if (!_soakActive)
            return;
        if (Game.TimeSpan < _soakNextAt)
            return;

        if (_soakStep >= SoakSteps)
        {
            _soakActive = false;
            Console.WriteLine($"SOAK-DONE pid={Environment.ProcessId} steps={_soakStep} t={Game.TimeSpan:F2}");
            return;
        }

        _soakNextAt = Game.TimeSpan + 1f;
        var action = _soakStep % 10 == 0 ? "cast" : _soakStep % 5 == 0 ? "item" : "ui";
        SendAction(action);
        _soakStep++;
    }

    private static void OnSyncReceived(JPlayer sender, string data)
    {
        Received.Add(data);
        var senderHandle = sender is null ? 0 : sender.Handle.ToInt64();
        Console.WriteLine($"MPV-RECV pid={Environment.ProcessId} sender={senderHandle} data={data} n={Received.Count} digest={Digest()}");

        if (!SyncHelper.TryDecode(data, out var fields) || fields.Length == 0)
            return;

        switch (fields[0])
        {
            case "move":
                if (!_hero.IsNull) UnitHelper.MoveToTask(_hero, 600f, 600f, 24f);
                break;
            case "cast":
                if (!_hero.IsNull && !_ability.IsNull)
                {
                    _hero.AddComponent(new CastRequest
                    {
                        ability = _ability,
                        targetX = 1700f,
                        targetY = 600f
                    });
                }
                break;
            case "damage":
                if (!_hero.IsNull && !_target.IsNull)
                {
                    Game.Store.CreateEntity(new DamageRequest
                    {
                        damage = new DamageBase
                        {
                            damage = 30f,
                            damageType = DamageType.Real,
                            damageSrc = DamageSrc.Skill,
                            source = _hero,
                            target = _target,
                            calcKey = 0
                        },
                        source = _hero,
                        target = _target
                    });
                }
                break;
            case "item":
                if (!_hero.IsNull && !_item.IsNull)
                    ItemHelper.RequestUse(_hero, _item);
                break;
            case "ui":
                _uiValue = "synced-" + fields[^1];
                if (_uiText != null)
                    _uiText.Text = _uiValue;
                break;
        }
    }

    private static void OnTick(UpdateTick tick)
    {
        if (!_setupReady)
        {
            if (_hero.IsNull || _target.IsNull || _item.IsNull)
                return;
            if (!_hero.TryGetComponent<UnitNative>(out var heroNative) || heroNative.unit.Handle == IntPtr.Zero)
                return;
            if (!_target.TryGetComponent<UnitNative>(out var targetNative) || targetNative.unit.Handle == IntPtr.Zero)
                return;
            if (!_hero.TryGetComponent<ItemSlotContainer>(out var slots) || slots.currentCount < 1)
                return;

            // 关闭原生自动索敌，避免探针单位互相平 A 干扰状态对照。
            JassApi.SetUnitAcquireRange(heroNative.unit, 0f);
            JassApi.SetUnitAcquireRange(targetNative.unit, 0f);
            JassApi.IssueImmediateOrder(heroNative.unit, "stop");
            JassApi.IssueImmediateOrder(targetNative.unit, "stop");
            AttributeHelper.SetCurrent(_target, AttributeHelper.Health, 600f);
            AttributeHelper.SetCurrent(_hero, AttributeHelper.Health, 300f);
            _setupReady = true;
            Console.WriteLine($"MPV-GAMEPLAY-READY pid={Environment.ProcessId} hero={_hero.Id} target={_target.Id}");
        }

        UpdateSoak();

        var x = _hero.TryGetComponent<Position>(out var posX) ? MathF.Round(posX.x / 5f) * 5f : -1f;
        var y = _hero.TryGetComponent<Position>(out var posY) ? MathF.Round(posY.y / 5f) * 5f : -1f;
        var moveDone = _hero.TryGetComponent<MoveTaskState>(out var moveState) && moveState.completed ? 1 : 0;
        var targetHp = MathF.Round(AttributeHelper.GetCurrent(_target, AttributeHelper.Health));
        var heroHp = MathF.Round(AttributeHelper.GetCurrent(_hero, AttributeHelper.Health));
        var state = $"x={x:F0} y={y:F0} move={moveDone} targetHp={targetHp:F0} heroHp={heroHp:F0} ui={_uiValue}";
        if (state == _lastState)
            return;
        _lastState = state;
        Console.WriteLine($"MPV-STATE {state}");
    }

    /// <summary>按接收顺序计算 FNV-1a 摘要，用于比对两个客户端收到的消息序列。</summary>
    private static string Digest()
    {
        var hash = 2166136261u;
        foreach (var item in Received)
        {
            foreach (var ch in item)
            {
                hash ^= ch;
                hash *= 16777619u;
            }

            hash ^= '\n';
            hash *= 16777619u;
        }

        return hash.ToString("x8");
    }

    private sealed class ProbeUnitTemplate : IUnitTemplate
    {
        public void Configure(Entity e)
        {
            UnitSpecBuilder.Create("mpv_unit")
                .Name("探针单位")
                .Attr(AttributeHelper.Health, 600f)
                .Attr(AttributeHelper.Mana, 300f)
                .Attr(AttributeHelper.AttackDamage, 20f)
                .ItemSlots(4)
                .AbilitySlots(4)
                .BuildTo(e);
        }
    }
}
