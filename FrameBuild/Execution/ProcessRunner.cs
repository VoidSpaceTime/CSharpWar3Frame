using System.Diagnostics;
using System.Text;

namespace War3FrameBuild.Execution;

/// <summary>异常或取消时，选择只清理启动的进程还是同时清理其进程树。</summary>
internal enum ProcessCleanupScope
{
    ProcessTree,
    ProcessOnly
}

/// <summary>指定子进程、参数及等待与清理策略。</summary>
internal sealed record ProcessRequest(string FileName, IReadOnlyList<string> Arguments,
    string? WorkingDirectory = null, TimeSpan? Timeout = null,
    ProcessCleanupScope CleanupScope = ProcessCleanupScope.ProcessTree,
    IReadOnlyDictionary<string, string>? Environment = null);

internal sealed record ProcessResult(int? ExitCode, string Output, string Error, bool Canceled = false)
{
    public bool Success => !Canceled && ExitCode == 0;
}

internal interface IProcessRunner
{
    Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken cancellationToken = default);
}

/// <summary>拥有单次子进程生命周期，同时排空输出；诊断只保留固定大小尾部。</summary>
internal sealed class ProcessRunner : IProcessRunner
{
    internal const int MaxOutputChars = 32 * 1024;

    public async Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken cancellationToken = default)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        lifetime.CancelAfter(request.Timeout ?? TimeSpan.FromMinutes(3));
        // 读取使用独立令牌：进程结束后仍需能主动停止残留管道读取。
        using var drain = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo(request.FileName)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                WorkingDirectory = request.WorkingDirectory ?? Environment.CurrentDirectory
            }
        };
        foreach (var arg in request.Arguments) process.StartInfo.ArgumentList.Add(arg);
        if (request.Environment != null)
        {
            foreach (var pair in request.Environment)
                process.StartInfo.Environment[pair.Key] = pair.Value;
        }
        var output = new StringBuilder();
        var error = new StringBuilder();
        Task readOutput = Task.CompletedTask, readError = Task.CompletedTask;
        var started = false;
        try
        {
            lifetime.Token.ThrowIfCancellationRequested();
            started = process.Start();
            if (!started) return new(null, "", "Process failed to start.");
            readOutput = DrainAsync(process.StandardOutput, output, drain.Token);
            readError = DrainAsync(process.StandardError, error, drain.Token);
            await process.WaitForExitAsync(lifetime.Token).ConfigureAwait(false);
            await DrainBoundedAsync(readOutput, readError, drain).ConfigureAwait(false);
            lifetime.Token.ThrowIfCancellationRequested();
            return new(process.ExitCode, output.ToString(), error.ToString());
        }
        catch (Exception exception) when (exception is OperationCanceledException or System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            var canceled = lifetime.IsCancellationRequested;
            lifetime.Cancel();
            if (started)
            {
                // 按请求限定清理范围，不按名称结束用户已有的进程。
                try
                {
                    if (!process.HasExited)
                        process.Kill(entireProcessTree: request.CleanupScope == ProcessCleanupScope.ProcessTree);
                    await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
                }
                catch (Exception cleanup) when (cleanup is InvalidOperationException or System.ComponentModel.Win32Exception or TimeoutException)
                {
                    exception = new AggregateException(exception, cleanup);
                }
            }
            await DrainBoundedAsync(readOutput, readError, drain).ConfigureAwait(false);
            return new(null, output.ToString(), error + Environment.NewLine + exception.Message, canceled);
        }
    }

    /// <summary>排空宽限期：残留写端不应让启动流程无限挂起。</summary>
    internal static readonly TimeSpan DrainGracePeriod = TimeSpan.FromSeconds(2);

    /// <summary>在宽限期内等待输出排空；超时则停止读取并保留已读部分。</summary>
    internal static async Task<bool> DrainBoundedAsync(Task output, Task error, CancellationTokenSource drain)
    {
        try
        {
            await Task.WhenAll(output, error).WaitAsync(DrainGracePeriod).ConfigureAwait(false);
            return true;
        }
        catch (TimeoutException)
        {
            drain.Cancel();
            return false;
        }
    }

    private static async Task DrainAsync(StreamReader reader, StringBuilder tail, CancellationToken cancellationToken)
    {
        var buffer = new char[4096];
        try
        {
            int count;
            while ((count = await reader.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false)) > 0)
            {
                tail.Append(buffer, 0, count);
                if (tail.Length > MaxOutputChars) tail.Remove(0, tail.Length - MaxOutputChars);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (IOException) when (cancellationToken.IsCancellationRequested) { }
    }
}
