using System.IO;
using System.IO.Pipes;
using System.Text;

namespace Prybin.App.Services;

public sealed class SingleInstanceService : IDisposable
{
    private const string MutexName = @"Local\Prybin_SingleInstance_v1";
    private const string PipeName = "Prybin_IPC_v1";
    private const int MaxArgs = 500;
    private const int MaxLineChars = 4096;

    private Mutex? _mutex;
    private CancellationTokenSource? _cts;

    public bool TryAcquirePrimary()
    {
        _mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        if (!createdNew)
        {
            _mutex.Dispose();
            _mutex = null;
        }

        return createdNew;
    }

    public static void SendArgsToPrimary(string[] args)
    {
        try
        {
            using var client = new NamedPipeClientStream(
                ".",
                PipeName,
                PipeDirection.Out,
                PipeOptions.CurrentUserOnly);
            client.Connect(1500);
            using var writer = new StreamWriter(client, Encoding.UTF8) { AutoFlush = true };
            foreach (var arg in args.Take(MaxArgs))
            {
                if (!string.IsNullOrEmpty(arg) && arg.Length <= MaxLineChars)
                {
                    writer.WriteLine(arg);
                }
            }
        }
        catch
        {
            // Primary instance may be exiting; ignore
        }
    }

    public void StartListening(Action<string[]> onArgsReceived)
    {
        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        _ = Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await using var server = new NamedPipeServerStream(
                        PipeName,
                        PipeDirection.In,
                        1,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

                    await server.WaitForConnectionAsync(token).ConfigureAwait(false);
                    using var reader = new StreamReader(server, Encoding.UTF8);
                    var args = new List<string>();
                    while (args.Count < MaxArgs && await reader.ReadLineAsync(token).ConfigureAwait(false) is { } line)
                    {
                        if (!string.IsNullOrWhiteSpace(line) && line.Length <= MaxLineChars)
                        {
                            args.Add(line);
                        }
                    }

                    onArgsReceived(args.ToArray());
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch
                {
                    await Task.Delay(200, token).ConfigureAwait(false);
                }
            }
        }, token);
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        try { _mutex?.ReleaseMutex(); } catch { }
        _mutex?.Dispose();
    }
}
