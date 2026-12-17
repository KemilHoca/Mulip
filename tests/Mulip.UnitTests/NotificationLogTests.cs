using Mulip.Application.Notifications;
using Mulip.Application.Storage;
using Mulip.Tests.Shared;

namespace Mulip.UnitTests;

public sealed class NotificationLogTests
{
    private readonly ManualClock _clock = new();
    private readonly MemoryDocuments _documents = new();

    [Fact]
    public async Task History_survives_reopening_and_lasts_seven_days()
    {
        var log = new NotificationLog(_documents, _clock);
        await log.AddAsync(NoticeLevel.Info, "ilk");
        _clock.Now += TimeSpan.FromDays(3);
        await log.AddAsync(NoticeLevel.Error, "ikinci");

        var reopened = new NotificationLog(_documents, _clock);
        await reopened.LoadAsync();
        Assert.Equal([("Error", "ikinci"), ("Info", "ilk")], reopened.Items.Select(item => (item.Level, item.Text)));

        _clock.Now += TimeSpan.FromDays(4);
        Assert.Equal("ikinci", Assert.Single(reopened.Items).Text);
        _clock.Now += TimeSpan.FromDays(3);
        Assert.Empty(reopened.Items);
    }

    [Fact]
    public async Task Clearing_is_saved_and_size_is_limited()
    {
        var log = new NotificationLog(_documents, _clock);
        for (var i = 0; i < NotificationLog.Limit + 5; i++)
        {
            await log.AddAsync(NoticeLevel.Info, $"{i}");
        }

        Assert.Equal(NotificationLog.Limit, log.Items.Count);
        await log.ClearAsync();
        Assert.Empty(log.Items);
        Assert.Empty(((NotificationBook)_documents.All[DocumentNames.Notifications]).Items);
    }

    [Fact]
    public async Task Damaged_or_unwritable_history_never_fails()
    {
        _documents.FailsToSave = true;
        var log = new NotificationLog(_documents, _clock);
        await log.AddAsync(NoticeLevel.Info, "yazılamadı");
        Assert.Single(log.Items);

        _documents.FailsToSave = false;
        _documents.Damaged.Add(DocumentNames.Notifications);
        var other = new NotificationLog(_documents, _clock);
        await other.AddAsync(NoticeLevel.Warning, "yeni");
        Assert.Equal([DocumentNames.Notifications], _documents.Preserved);
        Assert.Single(other.Items);
    }
}
