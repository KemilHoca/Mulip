using Mulip.Application.Storage;

namespace Mulip.UnitTests;

public sealed class WorkFileTests
{
    [Fact]
    public async Task Briefly_locked_file_is_deleted_when_the_lock_ends()
    {
        var path = Path.GetTempFileName();
        var holder = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var deleting = WorkFile.DeleteAsync(path, "test");
        await Task.Delay(300, TestContext.Current.CancellationToken);
        await holder.DisposeAsync();
        await deleting;
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task Missing_file_and_folder_are_ignored()
    {
        await WorkFile.DeleteAsync(null, "test");
        await WorkFile.DeleteAsync("", "test");
        await WorkFile.DeleteAsync(Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}", "yok.flac"), "test");
    }
}
