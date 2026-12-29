using System;
using System.Collections.Generic;
using Friflo.Engine.ECS;
using War3Frame.Components;
using War3Frame.Helpers;
using War3Frame.Src.Components;
using War3Frame.TemplateInit;

namespace War3Frame.Scripts.Process;

/// <summary>
/// 原生战斗投影手动验证场景（环境变量 WAR3FRAME_MANUAL_PROBE=1 时启用）：
/// 数字键 1..9/0 切换眩晕、定身、缴械、闪电链、变形、隐身、显隐、视野、无敌、冻结，再按解除；
/// 仅用于客户端肉眼核对表现，状态与调用结果同时写入日志（MNP 前缀）。
/// </summary>
public static class NativeCombatManualScenario
{
    private const string Prefix = "mnp";
    private const string FootmanModel = "units\\human\\Footman\\Footman.mdl";
    private const string SheepModel = "units\\critters\\Sheep\\Sheep.mdl";
    private const string StunModel = "Abilities\\Spells\\Human\\Thunderclap\\ThunderclapTarget.mdl";
    private const string InvulnerableModel = "Abilities\\Spells\\Human\\DivineShield\\DivineShieldTarget.mdl";

    private const int ToggleCount = 9;
    private const int IdxStun = 0;
    private const int IdxRoot = 1;
    private const int IdxDisarm = 2;
    private const int IdxPolymorph = 3;
    private const int IdxInvisible = 4;
    private const int IdxDetect = 5;
    private const int IdxSight = 6;
    private const int IdxInvulnerable = 7;
    private const int IdxFreeze = 8;

    private static bool _hooked;
    private static bool _ready;
    private static UIFrame? _uiRoot;
    private static JPlayer? _p0;
    private static Entity _hero;
    private static readonly Entity[] _targets = new Entity[3];
    private static Entity _stealthTarget;
    private static Entity _farTarget;
    private static Entity _ability;
    private static Entity _stealthSource;
    private static readonly Entity[] _sources = new Entity[ToggleCount];
    private static readonly bool[] _active = new bool[ToggleCount];
    private static readonly float[] _chainBefore = new float[3];
    private static Entity? _invulnEffect;
    private static float _chainLogAt = -1f;

    /// <summary>挂接按键、同步消费与每帧更新；需在 War3Init 前调用。</summary>
    public static void Register()
    {
        if (_hooked)
            return;
        _hooked = true;
        if (!UnitTemplate.HasTemplate("manual_hero"))
            UnitTemplate.Register("manual_hero", new HeroTemplate());
        if (!UnitTemplate.HasTemplate("manual_dummy"))
            UnitTemplate.Register("manual_dummy", new DummyTemplate());

        UIInput.EnableKeyEvents = true;
        UIInput.KeyDown += OnKeyDown;
        UISyncBridge.Consume(Prefix, OnSyncReceived);
        Game.Tick += OnTick;
        Console.WriteLine($"MNP-REGISTER pid={Environment.ProcessId}");
    }

    /// <summary>War3Init 后创建英雄与木桩、配置眩晕特效并登记同步事件槽位。</summary>
    public static void AttachRoot()
    {
        _p0 = JassApi.Player(0);
        // UIInput.Pump 无 Root 时会丢弃按键队列；用不拦截鼠标的全屏根节点启用键盘分发。
        _uiRoot = new UIFrame(0)
        {
            Size = new UIVec(1f, 1f),
            Position = new UIVec(0.5f, 0.5f),
            MouseFilter = MouseFilter.Ignore
        };
        _uiRoot.FlushLayout();
        UIInput.Root = _uiRoot;
        JassApi.ClearTextMessages();
        ControlPresentationRegistry.Configure(ControlType.Stun, StunModel, EffectAttachType.Overhead);
        for (var i = 0; i < ToggleCount; i++)
            _sources[i] = Game.Store.CreateEntity();

        _hero = UnitHelper.CreateUnit("manual_hero", _p0, 0f, 0f);
        _hero.AddComponent(new UnitFreezeTint { red = 120, green = 190, blue = 255, alpha = 255 });
        _targets[0] = UnitHelper.CreateUnit("manual_dummy", JassApi.Player(1), 250f, 0f);
        _targets[1] = UnitHelper.CreateUnit("manual_dummy", JassApi.Player(1), 380f, 120f);
        _targets[2] = UnitHelper.CreateUnit("manual_dummy", JassApi.Player(1), 380f, -120f);
        _stealthTarget = UnitHelper.CreateUnit("manual_dummy", JassApi.Player(1), -500f, 0f);
        _farTarget = UnitHelper.CreateUnit("manual_dummy", JassApi.Player(1), 2000f, 0f);

        // 左侧隐身木桩用于观察“显隐/反隐”投影：无侦测时不可见，开启 7 后进入视野。
        _stealthSource = Game.Store.CreateEntity();
        ModifyHelper.AddModifierToUnit(_stealthTarget, AttributeHelper.Invisible, _stealthSource, ModifyType.Flat, 1f);

        var p0 = PlayerHelper.GetPlayer(0);
        var p1 = PlayerHelper.GetPlayer(1);
        PlayerHelper.SetAlliance(p0, p1, false);
        PlayerHelper.SetNeutral(p0, p1, false);

        _ability = AbilityHelper.CreateAbility("manual_chain", 1, null, Game.Store);
        AbilitySpecBuilder.Create("manual_chain")
            .Name("手动闪电链")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 9999f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .OnEffect(e => e.ChainLightning(
                AbilityValue.Constant(80f), DamageType.Magical, DamageSrc.Skill,
                maxJumps: 3, decay: 0.7f, radius: AbilityValue.Constant(350f),
                lightningCode: "CLPB", lightningDuration: 0.8f))
            .BuildTo(_ability, 1);

        Console.WriteLine($"MNP-ATTACH pid={Environment.ProcessId} hero={_hero.Id}");
    }

    /// <summary>本地按键只投递同步意图，由同步 tick 的处理器执行状态变更。</summary>
    private static void OnKeyDown(UIKeyEvent keyEvent)
    {
        var token = keyEvent.Key switch
        {
            UIKey.D1 => "1",
            UIKey.D2 => "2",
            UIKey.D3 => "3",
            UIKey.D4 => "4",
            UIKey.D5 => "5",
            UIKey.D6 => "6",
            UIKey.D7 => "7",
            UIKey.D8 => "8",
            UIKey.D9 => "9",
            UIKey.D0 => "0",
            _ => null
        };
        if (token is null)
            return;
        Console.WriteLine($"MNP-KEY pid={Environment.ProcessId} key={token}");
        UISyncBridge.Send(Prefix, SyncHelper.Encode("toggle", token));
    }

    /// <summary>同步 tick 执行按键对应的投影切换/闪电链释放。</summary>
    private static void OnSyncReceived(JPlayer sender, string data)
    {
        if (!SyncHelper.TryDecode(data, out var fields) || fields.Length < 2 || fields[0] != "toggle")
            return;
        if (!_ready)
        {
            Announce("场景尚未就绪");
            return;
        }

        switch (fields[1])
        {
            case "1":
                ToggleStun();
                break;
            case "2":
                ToggleRoot();
                break;
            case "3":
                ToggleDisarm();
                break;
            case "4":
                CastChainLightning();
                break;
            case "5":
                TogglePolymorph();
                break;
            case "6":
                ToggleInvisible();
                break;
            case "7":
                ToggleDetect();
                break;
            case "8":
                ToggleSight();
                break;
            case "9":
                ToggleInvulnerable();
                break;
            case "0":
                ToggleFreeze();
                break;
        }
    }

    /// <summary>等待原生单位就绪后关闭自动交战、选中英雄并居中镜头。</summary>
    private static void OnTick(UpdateTick tick)
    {
        if (!_ready)
        {
            if (_hero.IsNull || !_hero.TryGetComponent<UnitNative>(out var heroNative)
                || heroNative.unit.Handle == IntPtr.Zero)
                return;
            foreach (var target in _targets)
                if (target.IsNull || !target.TryGetComponent<UnitNative>(out var native) || native.unit.Handle == IntPtr.Zero)
                    return;
            if (_stealthTarget.IsNull || !_stealthTarget.TryGetComponent<UnitNative>(out var stealthNative)
                || stealthNative.unit.Handle == IntPtr.Zero)
                return;
            if (_farTarget.IsNull || !_farTarget.TryGetComponent<UnitNative>(out var farNative)
                || farNative.unit.Handle == IntPtr.Zero)
                return;

            StopUnit(_hero);
            foreach (var target in _targets)
                StopUnit(target);
            StopUnit(_stealthTarget);
            StopUnit(_farTarget);
            JassApi.ClearSelection();
            JassApi.SelectUnit(heroNative.unit, true);
            JassApi.SetCameraPosition(0f, 0f);
            _ready = true;
            Console.WriteLine($"MNP-READY pid={Environment.ProcessId} hero={_hero.Id}");
            if (_p0 is not null)
            {
                JassApi.DisplayTimedTextToPlayer(_p0, 0f, 0f, 180f,
                    "[MNP] 1眩晕 2定身 3缴械 4闪电链 5变形 6隐身 7显隐 8视野 9无敌 0冻结 (再按解除)");
                JassApi.DisplayTimedTextToPlayer(_p0, 0f, 0f, 180f,
                    "[MNP] 7=反隐木桩(左) 8=远处木桩(右x=2000) 4=闪电链木桩(右)");
            }
        }

        if (_chainLogAt > 0f && Game.TimeSpan >= _chainLogAt)
        {
            _chainLogAt = -1f;
            var parts = new List<string>();
            for (var i = 0; i < _targets.Length; i++)
            {
                var hp = AttributeHelper.GetCurrent(_targets[i], AttributeHelper.Health);
                parts.Add($"T{i + 1}={hp:F0}(-{_chainBefore[i] - hp:F0})");
            }
            Announce("闪电链结算 " + string.Join(" ", parts));
        }
    }

    private static void ToggleStun() => ToggleAndAnnounce(IdxStun, AttributeHelper.Stun, 1f, "1 眩晕");
    private static void ToggleRoot() => ToggleAndAnnounce(IdxRoot, AttributeHelper.Root, 1f, "2 定身");
    private static void ToggleDisarm() => ToggleAndAnnounce(IdxDisarm, AttributeHelper.NoAttack, 1f, "3 缴械");
    private static void ToggleInvisible() => ToggleAndAnnounce(IdxInvisible, AttributeHelper.Invisible, 1f, "6 隐身");
    private static void ToggleDetect() => ToggleAndAnnounce(IdxDetect, AttributeHelper.DetectRange, 1000f, "7 显隐(1000)");
    private static void ToggleSight() => ToggleAndAnnounce(IdxSight, AttributeHelper.SightBonus, 2000f, "8 视野(+2000)");
    private static void ToggleFreeze() => ToggleAndAnnounce(IdxFreeze, AttributeHelper.Freeze, 1f, "0 冻结");

    private static void ToggleInvulnerable()
    {
        var on = ToggleAndAnnounce(IdxInvulnerable, AttributeHelper.Invulnerable, 1f, "9 无敌");
        if (on)
        {
            _invulnEffect = EffectHelper.CreateAttached(_hero, InvulnerableModel, EffectAttachType.Origin);
        }
        else if (_invulnEffect is Entity effect && !effect.IsNull)
        {
            EffectHelper.Destroy(effect);
            _invulnEffect = null;
        }
    }

    private static void TogglePolymorph()
    {
        var next = !_active[IdxPolymorph];
        if (next)
        {
            UnitFormHelper.Apply(_hero, SheepModel, FootmanModel, _sources[IdxPolymorph], priority: 1);
            // 变形附带缴械（预设阶段由 Add/Remove 组合，这里验证组合效果）。
            ModifyHelper.AddModifierToUnit(_hero, AttributeHelper.NoAttack, _sources[IdxPolymorph], ModifyType.Flat, 1f);
        }
        else
        {
            UnitFormHelper.Remove(_hero, _sources[IdxPolymorph]);
            ModifyHelper.RemoveModifiersFromSource(_sources[IdxPolymorph]);
        }
        _active[IdxPolymorph] = next;
        Announce($"5 变形+缴械 {(next ? "开(羊/禁攻)" : "关(恢复步兵)")}");
    }

    /// <summary>切换单个属性来源并播报开关状态。</summary>
    private static bool ToggleAndAnnounce(int index, int attrTypeId, float value, string label)
    {
        var next = !_active[index];
        if (next)
            ModifyHelper.AddModifierToUnit(_hero, attrTypeId, _sources[index], ModifyType.Flat, value);
        else
            ModifyHelper.RemoveModifiersFromSource(_sources[index]);
        _active[index] = next;
        Announce($"{label} {(next ? "开" : "关")}");
        return next;
    }

    private static void CastChainLightning()
    {
        if (_ability.IsNull || _targets[0].IsNull)
            return;
        for (var i = 0; i < _targets.Length; i++)
            _chainBefore[i] = AttributeHelper.GetCurrent(_targets[i], AttributeHelper.Health);
        var triggered = AbilityEffectHelper.TriggerBehaviorEffect(
            _hero, _ability, AbilityBehaviorTrigger.OnEffect, _targets[0]);
        _chainLogAt = Game.TimeSpan + 0.4f;
        Announce(triggered ? "4 闪电链 触发" : "4 闪电链 触发失败");
    }

    private static void StopUnit(Entity unit)
    {
        if (!unit.TryGetComponent<UnitNative>(out var native) || native.unit is null || native.unit.Handle == IntPtr.Zero)
            return;
        JassApi.SetUnitAcquireRange(native.unit, 0f);
        JassApi.IssueImmediateOrder(native.unit, "stop");
    }

    private static void Announce(string message)
    {
        Console.WriteLine($"MNP {message}");
        if (_p0 is not null)
            JassApi.DisplayTimedTextToPlayer(_p0, 0f, 0f, 6f, "[MNP] " + message);
    }

    private sealed class HeroTemplate : IUnitTemplate
    {
        public void Configure(Entity e)
        {
            UnitSpecBuilder.Create("manual_hero")
                .Name("手动测试英雄")
                .Attr(AttributeHelper.Health, 2000f)
                .Attr(AttributeHelper.Mana, 500f)
                .Attr(AttributeHelper.MoveSpeed, 320f)
                .Attr(AttributeHelper.AttackDamage, 25f)
                .ItemSlots(4)
                .AbilitySlots(4)
                .BuildTo(e);
        }
    }

    private sealed class DummyTemplate : IUnitTemplate
    {
        public void Configure(Entity e)
        {
            UnitSpecBuilder.Create("manual_dummy")
                .Name("手动测试木桩")
                .Attr(AttributeHelper.Health, 100000f)
                .Attr(AttributeHelper.MoveSpeed, 0f)
                .Attr(AttributeHelper.AttackDamage, 0f)
                .ItemSlots(1)
                .AbilitySlots(1)
                .BuildTo(e);
        }
    }
}
