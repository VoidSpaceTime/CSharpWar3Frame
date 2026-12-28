using System.Diagnostics;
using System.Globalization;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame;
using War3Frame.Components;
using War3Frame.Helpers;
using War3Frame.Src.Systems;
using War3Frame.Systems.Time;

namespace War3Frame.Regression;

/// <summary>
/// 性能基线测量入口：通过 <c>War3Frame.Regression perf</c> 运行，输出各目标规模下的平均/最小/最大耗时与分配量。
/// 只作为基线记录，不设通过阈值。
/// </summary>
internal static class PerformanceBaseline
{
    private const int Iterations = 20;

    internal static int Run()
    {
        Console.WriteLine("PERF baseline begin");
        AttributeCalculation();
        BuffDuration();
        SpatialGridAndQuery();
        UiLayout();
        Console.WriteLine("PERF baseline end");
        return 0;
    }

    private static void AttributeCalculation()
    {
        const int count = 2000;
        const int attrsPerUnit = 3;
        var store = new EntityStore();
        var attrs = new List<Entity>(count * attrsPerUnit);
        var root = new SystemRoot(store);
        root.Add(new AttrCalculationSystem());
        for (var i = 0; i < count; i++)
        {
            var unit = store.CreateEntity(new Position { x = i % 100, y = i / 100, z = 0f });
            foreach (var attrId in new[] { AttributeHelper.Health, AttributeHelper.AttackDamage, AttributeHelper.HealthRegen })
            {
                var attr = AttributeHelper.GetOrCreateAttr(unit, attrId, 1000f);
                attrs.Add(attr);
            }
        }

        foreach (var attr in attrs)
            attr.AddTag<AttrDirty>();
        root.Update(new UpdateTick(0.05f, 0f));

        Measure($"attr-calc units={count} attrs={count * attrsPerUnit}", () =>
        {
            foreach (var attr in attrs)
                attr.AddTag<AttrDirty>();
            root.Update(new UpdateTick(0.05f, 0f));
        });
    }

    private static void BuffDuration()
    {
        const int count = 1000;
        var store = new EntityStore();
        var root = new SystemRoot(store);
        root.Add(new DurationSystem());
        root.Add(new BuffDurationSystem());
        for (var i = 0; i < count; i++)
        {
            var unit = store.CreateEntity(new Position { x = i % 50, y = i / 50, z = 0f });
            AttributeHelper.GetOrCreateAttr(unit, AttributeHelper.AttackDamage, 10f);
            BuffHelper.AddTimedBuff(store, unit, unit, "perf-buff-" + i, AttributeHelper.AttackDamage,
                ModifyType.Flat, 5f, 10000f);
        }

        root.Update(new UpdateTick(0.05f, 0f));
        Measure($"buff-duration buffs={count}", () => root.Update(new UpdateTick(0.05f, 0f)));
    }

    private static void SpatialGridAndQuery()
    {
        const int count = 2000;
        const int queries = 200;
        var store = new EntityStore();
        for (var i = 0; i < count; i++)
            store.CreateEntity(new Position { x = i % 50 * 10f, y = i / 50 * 10f, z = 0f });
        var root = new SystemRoot(store);
        root.Add(new SpatialGridSystem());
        root.Update(new UpdateTick(0.05f, 0f));

        Measure($"spatial-grid-rebuild units={count}", () => root.Update(new UpdateTick(0.05f, 0f)));
        Measure($"spatial-circle-query units={count} queries={queries}", () =>
        {
            for (var i = 0; i < queries; i++)
                _ = GroupHelper.FindInCircle(default, 250f, 200f, 150f);
        });
        GroupHelper.Grid.Clear();
    }

    private static void UiLayout()
    {
        const int count = 1000;
        UIContext.Default.ResetForTests();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();
        var previousNative = UIRuntime.NativeReady;
        UIRuntime.NativeReady = false;
        try
        {
            var root = new UIFrame(0);
            root.Size = new UIVec(1f, 1f);
            root.Position = new UIVec(0.5f, 0.5f);
            for (var i = 0; i < count; i++)
            {
                var button = new UIButton(0);
                button.Size = new UIVec(0.02f, 0.02f);
                button.Position = new UIVec(0.05f + i % 50 * 0.018f, 0.05f + i / 50 * 0.04f);
                root.AddChild(button);
            }

            root.FlushLayout();
            Measure($"ui-layout controls={count + 1}", () =>
            {
                root.Context.EnqueueLayoutTree(root);
                root.FlushLayout();
            });
            root.Destroy();
        }
        finally
        {
            UIContext.Default.ResetForTests();
            UIInput.ResetDispatch();
            UIHitRegistry.Reset();
            UIRuntime.NativeReady = previousNative;
        }
    }

    private static void Measure(string name, Action action)
    {
        action(); // warm-up
        var times = new double[Iterations];
        var allocatedBefore = GC.GetTotalAllocatedBytes(precise: false);
        var watch = new Stopwatch();
        for (var i = 0; i < Iterations; i++)
        {
            watch.Restart();
            action();
            watch.Stop();
            times[i] = watch.Elapsed.TotalMilliseconds;
        }

        var allocated = GC.GetTotalAllocatedBytes(precise: false) - allocatedBefore;
        Array.Sort(times);
        var average = 0.0;
        foreach (var time in times)
            average += time;
        average /= times.Length;
        var line = string.Create(CultureInfo.InvariantCulture,
            $"PERF {name} avg_ms={average:F3} min_ms={times[0]:F3} max_ms={times[^1]:F3} alloc_kb_per_op={allocated / 1024.0 / Iterations:F1}");
        Console.WriteLine(line);
    }
}
