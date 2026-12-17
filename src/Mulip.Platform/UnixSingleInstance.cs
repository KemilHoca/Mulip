using System.IO.Pipes;
using Mulip.Application.Playback;

namespace Mulip.Platform;

/// <summary>
/// Linux ve macOS: veri klasöründeki kilit dosyası tek süreci, adlandırılmış kanal da ikinci açılışın haberini sağlar.
/// Süreç çökerse işletim sistemi kilidi kendisi bırakır.
/// </summary>
internal sealed class UnixSingleInstance : ISingleInstance
{
    private static readonly TimeSpan SignalLimit = TimeSpan.FromSeconds(2);

    private readonly CancellationTokenSource _stop = new();
    private readonly FileStream? _lock;

    /// <param name="name">Aynı veri klasörünü kullanan süreçlerde aynı olan ad.</param>
    public UnixSingleInstance(string dataFolder, string name)
    {
        try
        {
            Directory.CreateDirectory(dataFolder);
            _lock = new FileStream(Path.Combine(dataFolder, "instance.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            IsFirst = true;
            _ = ListenAsync(name, _stop.Token);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Kilit başka bir Mulip'tedir. Kimse yanıt vermiyorsa (ör. salt okunur disk) uygulama yine açılır.
            IsFirst = !TrySignal(name);
        }
    }

    public event EventHandler? ActivationRequested;

    public bool IsFirst { get; }

    public void Dispose()
    {
        _stop.Cancel();
        _lock?.Dispose();
    }

    private async Task ListenAsync(string name, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                using var server = new NamedPipeServerStream(
                    name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await server.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
                ActivationRequested?.Invoke(this, EventArgs.Empty);
                try
                {
                    await server.WriteAsync(new byte[] { 1 }, cancellationToken).ConfigureAwait(false);
                }
                catch (IOException)
                {
                    // Karşı taraf yanıtı beklemeden kapandı; haber alınmıştır.
                }
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or IOException or UnauthorizedAccessException)
        {
            // Kanal açılamazsa yalnız ikinci açılış pencereyi öne getiremez.
        }
    }

    /// <summary>
    /// Bağlantı kurulması yetmez: kanal tam o anda yenileniyorsa haber kaybolur. Yanıt gelene kadar yeniden denenir.
    /// </summary>
    private static bool TrySignal(string name)
    {
        for (var end = DateTime.UtcNow + SignalLimit; DateTime.UtcNow < end;)
        {
            try
            {
                using var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
                client.Connect(SignalLimit);
                if (client.ReadByte() == 1)
                {
                    return true;
                }
            }
            catch (Exception exception) when (exception is TimeoutException or IOException or UnauthorizedAccessException)
            {
                // Aşağıda kısa bir süre beklenip yeniden denenir.
            }

            Thread.Sleep(20);
        }

        return false;
    }
}
