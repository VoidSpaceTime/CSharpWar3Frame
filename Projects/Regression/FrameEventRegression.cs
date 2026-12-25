using System.Reflection;

namespace War3Frame.Regression;

/// <summary>FrameHelper 事件注册缓存的编译回归宿主。</summary>
internal static class FrameEventRegression
{
    internal static void Register(List<RegressionCase> tests)
    {
        tests.Add(new("correctness", "UI-frame-event-callback-cache", CallbackCache));
    }

    private static readonly Lazy<Assembly> Compiled = new(() => CompilationTest.Emit(CompilationTest.Create(
        "global using System; global using System.Collections.Generic;",
        CompilationTest.Read("War3Frame/Src/Core/UI/FrameEventRouter.cs"),
        CompilationTest.Read("War3Frame/Src/Core/GameContext.cs"),
        Stubs)));

    private static void CallbackCache()
    {
        var assembly = Compiled.Value;
        var router = assembly.GetType("War3Frame.FrameEventRouter")!;
        var register = router.GetMethod("Register", BindingFlags.Static | BindingFlags.NonPublic)!;
        var remove = router.GetMethod("RemoveFrame", BindingFlags.Static | BindingFlags.NonPublic)!;
        var recording = assembly.GetType("War3Frame.FrameEventRecording")!;
        var calls = (List<string>)recording.GetField("Calls")!.GetValue(null)!;
        var last = recording.GetField("Last")!;
        var invoked = new List<string>();
        var contextType = assembly.GetType("War3Frame.GameContext")!;
        var currentProperty = contextType.GetProperty("Current")!;

        Action first = () => invoked.Add("first:" + currentProperty.GetValue(null));
        Action second = () => invoked.Add("second:" + currentProperty.GetValue(null));

        register.Invoke(null, [10, 1, first, true, false]);
        Check.That(calls.SequenceEqual(new[] { "sync:10:1:True" }), "first registration calls native once");
        ((Action)last.GetValue(null)!).Invoke();
        Check.That(invoked.SequenceEqual(new[] { "first:Sync" }),
            "sync frame callback dispatches in Sync context");

        register.Invoke(null, [10, 1, second, true, false]);
        Check.That(calls.Count == 1, "same-mode re-registration does not call native again");
        ((Action)last.GetValue(null)!).Invoke();
        Check.That(invoked.SequenceEqual(new[] { "first:Sync", "second:Sync" }),
            "dispatch uses the latest callback in Sync context");

        register.Invoke(null, [10, 1, second, false, true]);
        Check.That(calls.Count == 2 && calls[^1] == "async:10:1", "async mode change re-registers natively");
        ((Action)last.GetValue(null)!).Invoke();
        Check.That(invoked[^1] == "second:Async", "async frame callback dispatches in Async context");

        register.Invoke(null, [10, 1, second, false, false]);
        Check.That(calls.Count == 3 && calls[^1] == "sync:10:1:False", "sync mode change re-registers natively");
        ((Action)last.GetValue(null)!).Invoke();
        Check.That(invoked[^1] == "second:Async", "sync=false frame callback dispatches in Async context");

        remove.Invoke(null, [10]);
        register.Invoke(null, [10, 1, first, true, false]);
        Check.That(calls.Count == 4, "destroy cleanup forces native re-registration for the reused frame");
    }

    private const string Stubs = """
        namespace War3Frame {
            public static class FrameEventRecording {
                public static readonly System.Collections.Generic.List<string> Calls = new();
                public static System.Action? Last;
            }
            public static class DzApi {
                public static void DzFrameSetScriptByCode(int frame, int eventId, System.Action callback, bool sync) {
                    FrameEventRecording.Calls.Add($"sync:{frame}:{eventId}:{sync}");
                    FrameEventRecording.Last = callback;
                }
                public static void DzFrameSetScriptByCodeAsync(int frame, int eventId, System.Action callback) {
                    FrameEventRecording.Calls.Add($"async:{frame}:{eventId}");
                    FrameEventRecording.Last = callback;
                }
            }
        }
        """;
}
