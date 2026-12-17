using Mulip.Application.Diagnostics;
using Mulip.Application.Storage;

namespace Mulip.Application.Notifications;

public enum NoticeLevel
{
    Info,
    Warning,
    Error,
}

/// <param name="Level"><see cref="NoticeLevel"/> adı. Metindir; yeni sürümün eklediği düzey dosyayı bozuk göstermez.</param>
/// <param name="Text">Kullanıcının gördüğü metin, o günkü dilde.</param>
public sealed record NotificationRecord(DateTimeOffset At, string Level, string Text);

public sealed record NotificationBook(IReadOnlyList<NotificationRecord> Items);

/// <summary>
/// Bildirim geçmişi: en fazla 7 gün (Belge 03 §17). İşlem geçmişinden ve hata günlüğünden ayrıdır, yedeğe girmez.
/// Yazılamaması uygulamayı etkilemez.
/// </summary>
public sealed class NotificationLog(IDocumentStore store, TimeProvider clock)
{
    /// <summary>Toplu işlemde dosya sınırsız büyümesin diye.</summary>
    public const int Limit = 500;

    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    private readonly SemaphoreSlim _lock = new(1, 1);
    private IReadOnlyList<NotificationRecord> _items = [];
    private bool _isLoaded;

    /// <summary>En yeni bildirim başta.</summary>
    public IReadOnlyList<NotificationRecord> Items => Trim(_items);

    public event EventHandler? Changed;

    public Task LoadAsync() => ChangeAsync(null);

    public Task AddAsync(NoticeLevel level, string text) =>
        ChangeAsync(items => [new NotificationRecord(clock.GetUtcNow(), level.ToString(), text), .. items]);

    public Task ClearAsync() => ChangeAsync(_ => []);

    private async Task ChangeAsync(Func<IReadOnlyList<NotificationRecord>, IReadOnlyList<NotificationRecord>>? change)
    {
        await _lock.WaitAsync();
        try
        {
            if (!_isLoaded)
            {
                await LoadCoreAsync();
            }

            if (change is not null)
            {
                _items = Trim(change(_items));
                if (_isLoaded)
                {
                    await store.SaveAsync(DocumentNames.Notifications, new NotificationBook(_items));
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("notifications", exception);
            // Bu oturumda görünür; sonraki bildirimle birlikte yeniden yazılır.
        }
        finally
        {
            _lock.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private IReadOnlyList<NotificationRecord> Trim(IEnumerable<NotificationRecord> items)
    {
        var now = clock.GetUtcNow();
        return [.. items.Where(item => now - item.At < Lifetime).OrderByDescending(item => item.At).Take(Limit)];
    }

    private async Task LoadCoreAsync()
    {
        try
        {
            _items = [.. _items, .. (await store.ReadAsync<NotificationBook>(DocumentNames.Notifications))?.Items ?? []];
            _isLoaded = true;
        }
        catch (InvalidDataException)
        {
            await store.PreserveAsync(DocumentNames.Notifications);
            _isLoaded = true;
        }
    }
}
