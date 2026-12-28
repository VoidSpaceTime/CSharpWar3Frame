using System;
using Friflo.Engine.ECS;
using War3Frame.Components;
using War3Frame.Components.Item;
using War3Frame.Helpers;
using War3Frame.Src.Components;
using War3Frame.TemplateInit;

namespace War3Frame.Scripts.Process;

/// <summary>
/// 客户端自动核心玩法垂直切片：模板单位创建 → 移动 → 施法/引导 → 伤害/Buff
/// → 死亡/复活/入池 → 物品装备/使用 → UI 点击/键盘。通过 Game.Tick 状态机驱动并输出 SLICE 日志。
/// </summary>
public static class GameplayVerticalSliceScenario
{
    private const float PhaseTimeoutSeconds = 6f;

    private enum Step
    {
        Setup,
        Native,
        Move,
        CastSetup,
        Casting,
        Buff,
        Dying,
        Reborn,
        Pooling,
        Equipping,
        UsingItem,
        Ui,
        Done,
        Failed
    }

    private static Step _step = Step.Setup;
    private static float _stepTime;
    private static bool _hooked;
    private static string _failure = string.Empty;

    private static Entity _hero;
    private static Entity _target;
    private static Entity _ability;
    private static Entity _item;

    private static bool _moveIssued;
    private static bool _castIssued;
    private static bool _sawCastState;
    private static bool _sawChannelState;
    private static float _targetHealthBeforeCast;

    private static bool _buffApplied;
    private static bool _buffObserved;
    private static float _attackDamageBefore;
    private static float _attackDamageBuffed;

    private static bool _deathIssued;
    private static bool _sawDead;
    private static string _lastLifePhase = string.Empty;

    private static bool _poolBuffAdded;
    private static bool _poolRequested;
    private static bool _poolAcquired;

    private static bool _equipRequested;
    private static bool _useRequested;
    private static float _healthBeforeUse;

    private static UIFrame? _panel;
    private static UIButton? _button;
    private static bool _uiQueued;
    private static int _pressed;
    private static int _keyDowns;

    /// <summary>挂接 Game.Tick 并注册切片专用单位模板（需在 War3Init 后调用一次）。</summary>
    public static void Register()
    {
        if (_hooked) return;
        _hooked = true;
        if (!UnitTemplate.HasTemplate("slice_unit"))
            UnitTemplate.Register("slice_unit", new SliceUnitTemplate());
        Game.Tick += OnTick;
        Console.WriteLine($"SLICE register pid={Environment.ProcessId}");
    }

    private sealed class SliceUnitTemplate : IUnitTemplate
    {
        public void Configure(Entity e)
        {
            UnitSpecBuilder.Create("slice_unit")
                .Name("切片单位")
                .Attr(AttributeHelper.Health, 600f)
                .Attr(AttributeHelper.Mana, 300f)
                .Attr(AttributeHelper.AttackDamage, 20f)
                .ItemSlots(4)
                .AbilitySlots(4)
                .BuildTo(e);
        }
    }

    private static void SetStep(Step step)
    {
        _step = step;
        _stepTime = 0f;
    }

    private static void Pass(string message)
        => Console.WriteLine($"SLICE PASS {message}");

    private static void Fail(string reason)
    {
        _failure = reason;
        _step = Step.Failed;
        Console.WriteLine($"SLICE FAIL {reason}");
    }

    private static void OnTick(UpdateTick tick)
    {
        if (_step is Step.Done or Step.Failed)
            return;

        _stepTime += tick.deltaTime;
        if (_stepTime > PhaseTimeoutSeconds)
        {
            Fail($"{_step} timeout");
            return;
        }

        switch (_step)
        {
            case Step.Setup: UpdateSetup(); break;
            case Step.Native: UpdateNative(); break;
            case Step.Move: UpdateMove(); break;
            case Step.CastSetup: UpdateCastSetup(); break;
            case Step.Casting: UpdateCasting(); break;
            case Step.Buff: UpdateBuff(); break;
            case Step.Dying: UpdateDying(); break;
            case Step.Reborn: UpdateReborn(); break;
            case Step.Pooling: UpdatePooling(); break;
            case Step.Equipping: UpdateEquipping(); break;
            case Step.UsingItem: UpdateUsingItem(); break;
            case Step.Ui: UpdateUi(); break;
        }
    }

    private static void UpdateSetup()
    {
        _hero = UnitHelper.CreateUnit("slice_unit", JassApi.Player(0), 0f, 0f);
        _target = UnitHelper.CreateUnit("slice_unit", JassApi.Player(1), 200f, 0f);

        // 角色关系设为敌对：玩家 0 与 1 非盟友、非中立。
        var p0 = PlayerHelper.GetPlayer(0);
        var p1 = PlayerHelper.GetPlayer(1);
        PlayerHelper.SetAlliance(p0, p1, false);
        PlayerHelper.SetNeutral(p0, p1, false);

        Console.WriteLine($"SLICE setup hero={_hero.Id} target={_target.Id}");
        SetStep(Step.Native);
    }

    private static void UpdateNative()
    {
        if (!_hero.TryGetComponent<UnitNative>(out var heroNative) || heroNative.unit.Handle == IntPtr.Zero)
            return;
        if (!_target.TryGetComponent<UnitNative>(out var targetNative) || targetNative.unit.Handle == IntPtr.Zero)
            return;

        var heroHealth = AttributeHelper.GetFinalValue(_hero, AttributeHelper.Health);
        var targetHealth = AttributeHelper.GetFinalValue(_target, AttributeHelper.Health);
        if (MathF.Abs(heroHealth - 600f) > 0.01f || MathF.Abs(targetHealth - 600f) > 0.01f)
            return;

        Pass($"native-create hero={heroNative.unit.Handle} target={targetNative.unit.Handle} health={heroHealth}/{targetHealth}");
        SetStep(Step.Move);
    }

    private static void UpdateMove()
    {
        if (!_moveIssued)
        {
            _moveIssued = true;
            UnitHelper.MoveToTask(_hero, 120f, 0f, 24f);
            Console.WriteLine("SLICE move issue target=120 arrival=24");
            return;
        }

        if (!_hero.TryGetComponent<Position>(out var position))
            return;

        if (position.x < 80f)
            return;

        Pass($"move x={position.x:F1}");
        SetStep(Step.CastSetup);
    }

    private static void UpdateCastSetup()
    {
        if (_ability.IsNull)
        {
            _ability = AbilityHelper.CreateAbility("slice_ability", 1, null, Game.Store);
            AbilitySpecBuilder.Create("slice_ability")
                .Name("切片技能")
                .TargetType(AbilityTargetType.Point)
                .BaseValue(AbilityHelper.Range, 9999f)
                .BaseValue(AbilityHelper.ManaCost, 0f)
                .BaseValue(AbilityHelper.CooldownDuration, 0f)
                .CastPoint(0.05f)
                .Backswing(0f)
                .Channel(0.2f, 0.1f)
                .OnEffect(e => e
                    .Area(TargetFilter.EnemyAlive, radius: AbilityValue.Constant(120f))
                    .Damage(AbilityValue.Constant(50f), DamageType.Magical, DamageSrc.Skill))
                .BuildTo(_ability, 1);
            AbilitySlotHelper.AttachAbilityToSlot(_hero, _ability, 0);
            Console.WriteLine($"SLICE ability created id={_ability.Id}");
            return;
        }

        if (!_castIssued)
        {
            _castIssued = true;
            _targetHealthBeforeCast = AttributeHelper.GetCurrent(_target, AttributeHelper.Health);
            _hero.AddComponent(new CastRequest
            {
                ability = _ability,
                targetX = 200f,
                targetY = 0f
            });
            Console.WriteLine($"SLICE cast issue targetHealth={_targetHealthBeforeCast:F1}");
            return;
        }

        _sawCastState |= _hero.HasComponent<CastState>();
        _sawChannelState |= _hero.HasComponent<ChannelState>();

        if (!_sawCastState)
            return;

        // 施法与引导状态都结束，且目标生命因技能伤害下降。
        if (_hero.HasComponent<CastState>() || _hero.HasComponent<ChannelState>())
            return;

        var healthAfter = AttributeHelper.GetCurrent(_target, AttributeHelper.Health);
        if (healthAfter >= _targetHealthBeforeCast - 1f)
            return;

        Pass($"cast/channel damage={_targetHealthBeforeCast - healthAfter:F1} sawChannel={_sawChannelState}");
        SetStep(Step.Buff);
    }

    private static void UpdateCasting() => UpdateCastSetup();

    private static void UpdateBuff()
    {
        if (!_buffApplied)
        {
            _buffApplied = true;
            _attackDamageBefore = AttributeHelper.GetFinalValue(_target, AttributeHelper.AttackDamage);
            BuffHelper.AddTimedBuff(Game.Store, _target, _hero, "slice_buff",
                AttributeHelper.AttackDamage, ModifyType.Flat, 10f, 0.4f);
            Console.WriteLine($"SLICE buff apply before={_attackDamageBefore:F1}");
            return;
        }

        var current = AttributeHelper.GetFinalValue(_target, AttributeHelper.AttackDamage);
        if (!_buffObserved)
        {
            if (MathF.Abs(current - (_attackDamageBefore + 10f)) <= 0.01f)
            {
                _buffObserved = true;
                _attackDamageBuffed = current;
            }
            return;
        }

        if (BuffHelper.HasBuff(_target, "slice_buff"))
            return;

        if (MathF.Abs(current - _attackDamageBefore) > 0.01f)
            return;

        Pass($"buff applied={_attackDamageBuffed:F1} expired={current:F1}");
        SetStep(Step.Dying);
    }

    private static void UpdateDying()
    {
        if (!_deathIssued)
        {
            _deathIssued = true;
            if (_target.TryGetComponent<UnitLifeState>(out var state))
            {
                state.rebornTime = 0.25f;
                _target.AddComponent(state);
            }

            if (!UnitHelper.KillUnit(_target, _hero))
            {
                Fail("KillUnit failed");
                return;
            }

            if (_target.TryGetComponent<TimerTask>(out var timer))
            {
                timer.interval = 0.15f;
                timer.remaining = 0.15f;
                _target.AddComponent(timer);
            }

            Console.WriteLine("SLICE death kill issued");
            return;
        }

        if (_target.TryGetComponent<UnitLifeState>(out var life))
        {
            _lastLifePhase = life.lifePhase.ToString();
            if (!life.isAlive || life.lifePhase != UnitLifecyclePhase.Alive)
                _sawDead = true;
        }

        if (!_sawDead)
            return;

        SetStep(Step.Reborn);
    }

    private static void UpdateReborn()
    {
        if (!_target.TryGetComponent<UnitLifeState>(out var life))
            return;

        _lastLifePhase = life.lifePhase.ToString();
        if (!(life.isAlive && life.lifePhase == UnitLifecyclePhase.Alive))
            return;

        Pass($"reborn phase={_lastLifePhase} health={AttributeHelper.GetCurrent(_target, AttributeHelper.Health):F1}");
        SetStep(Step.Pooling);
    }

    private static void UpdatePooling()
    {
        if (!_poolBuffAdded)
        {
            _poolBuffAdded = true;
            BuffHelper.AddTimedBuff(Game.Store, _target, _hero, "slice_pool_buff",
                AttributeHelper.AttackDamage, ModifyType.Flat, 5f, 5f);
            Console.WriteLine("SLICE pool buff added");
            return;
        }

        if (!_poolRequested)
        {
            _poolRequested = true;
            if (!UnitHelper.RequestPool(_target))
            {
                Fail("RequestPool failed");
                return;
            }

            if (BuffHelper.HasBuff(_target, "slice_pool_buff"))
                return;

            Console.WriteLine("SLICE pool entered buffs-cleared");
            return;
        }

        if (!_poolAcquired)
        {
            if (!_target.TryGetComponent<UnitLifeState>(out var pooled) || pooled.lifePhase != UnitLifecyclePhase.Pooled)
                return;

            if (!UnitHelper.AcquirePooled(_target))
            {
                Fail("AcquirePooled failed");
                return;
            }

            _poolAcquired = true;
            return;
        }

        if (_target.TryGetComponent<UnitLifeState>(out var alive) && alive.isAlive && alive.lifePhase == UnitLifecyclePhase.Alive)
        {
            Pass("pool cycle");
            SetStep(Step.Equipping);
        }
    }

    private static void UpdateEquipping()
    {
        if (!_equipRequested)
        {
            _equipRequested = true;
            _item = Game.Store.CreateEntity();
            ItemSpecBuilder.Create("slice_item")
                .Name("切片治疗护符")
                .Stack(1, 1)
                .Usable(consumable: true)
                .UseAbility(e => e.Heal(AbilityValue.Constant(120f)))
                .BuildTo(_item);
            if (!ItemHelper.EquipToUnit(_item, _hero, 0))
            {
                Fail("EquipToUnit failed");
                return;
            }

            Console.WriteLine($"SLICE item equip requested item={_item.Id}");
            return;
        }

        if (!_hero.TryGetComponent<ItemSlotContainer>(out var slots) || slots.currentCount < 1)
            return;

        Pass("item equipped");
        SetStep(Step.UsingItem);
    }

    private static void UpdateUsingItem()
    {
        if (!_useRequested)
        {
            _useRequested = true;
            _healthBeforeUse = 200f;
            AttributeHelper.SetCurrent(_hero, AttributeHelper.Health, _healthBeforeUse);
            ItemHelper.RequestUse(_hero, _item);
            Console.WriteLine($"SLICE item use request health={AttributeHelper.GetCurrent(_hero, AttributeHelper.Health):F1}");
            return;
        }

        var health = AttributeHelper.GetCurrent(_hero, AttributeHelper.Health);
        if (health < _healthBeforeUse + 60f)
            return;

        if (!_item.IsNull)
            return;

        Pass($"item heal health={_healthBeforeUse:F1}->{health:F1} consumed=true");
        SetStep(Step.Ui);
    }

    private static void UpdateUi()
    {
        if (_panel is null)
        {
            _panel = new UIFrame(0);
            _panel.Size = new UIVec(0.4f, 0.4f);
            _panel.Position = new UIVec(0.5f, 0.5f);
            _button = new UIButton(0);
            _button.Size = new UIVec(0.2f, 0.2f);
            _button.Position = new UIVec(0.5f, 0.5f);
            _panel.AddChild(_button);
            _panel.FlushLayout();
            UIInput.Root = _panel;
            _button.Pressed += _ => _pressed++;
            UIInput.KeyDown += OnKeyDown;
            return;
        }

        if (!_uiQueued)
        {
            _uiQueued = true;
            var local = JassApi.GetPlayerId(JassApi.GetLocalPlayer());
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyDown, 0, 0, local, 0, (int)UIKey.Z, Game.AsyncTime));
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyUp, 0, 0, local, 0, (int)UIKey.Z, Game.AsyncTime));
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.LeftDown, 0.5f, 0.5f, local, 0, 0, Game.AsyncTime));
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.LeftUp, 0.5f, 0.5f, local, 0, 0, Game.AsyncTime));
            Console.WriteLine("SLICE ui input queued");
            return;
        }

        if (_pressed < 1 || _keyDowns < 1)
            return;

        Pass($"ui click={_pressed} key={_keyDowns}");
        _step = Step.Done;
        Console.WriteLine($"SLICE DONE PASS pid={Environment.ProcessId}");
    }

    private static void OnKeyDown(UIKeyEvent e)
    {
        if (e.Key == UIKey.Z)
            _keyDowns++;
    }
}
