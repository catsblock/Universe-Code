using System.IO;
using System.IO.Pipes;
using System.Text;

namespace UniverseWidgets.Windows.SystemTray;

public sealed class SingleInstanceCoordinator : IDisposable
{
    private const string MutexName = @"Local\CatsBlock.UniverseWidgets.SingleInstance";
    private const string PipeName = "CatsBlock.UniverseWidgets.IPC";

    private readonly Mutex _mutex;
    private readonly bool _isPrimary;
    private CancellationTokenSource? _cts;
    private Task? _serverTask;

    public bool IsPrimaryInstance => _isPrimary;
    public event EventHandler<string>? CommandReceived;

    public SingleInstanceCoordinator()
    {
        _mutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        _isPrimary = createdNew;
    }

    public void StartServer()
    {
        if (!_isPrimary || _serverTask is not null)
        {
            return;
        }

        _cts = new CancellationTokenSource();
        _serverTask = Task.Run(() => ListenLoopAsync(_cts.Token));
    }

    public static bool TrySendToPrimary(string command, int timeoutMs = 1500)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(timeoutMs);
            var bytes = Encoding.UTF8.GetBytes(command);
            client.Write(bytes, 0, bytes.Length);
            client.Flush();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private async Task ListenLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var server = new NamedPipeServerStream(PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                await server.WaitForConnectionAsync(ct).ConfigureAwait(false);
                using var reader = new StreamReader(server, Encoding.UTF8);
                string message = await reader.ReadToEndAsync(ct).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(message))
                {
                    CommandReceived?.Invoke(this, message.Trim());
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                await Task.Delay(150, ct).ConfigureAwait(false);
            }
        }
    }

    public void Dispose()
    {
        _cts?.Cancel();
        try { _serverTask?.Wait(500); } catch { }
        _cts?.Dispose();
        if (_isPrimary)
        {
            try { _mutex.ReleaseMutex(); } catch { }
        }
        _mutex.Dispose();
    }
}
