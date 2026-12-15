using System.Text;
using Mulip.Infrastructure.Storage;

namespace Mulip.UnitTests;

public sealed class AtomicFileWriterTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    private string FilePath => Path.Combine(_directory.Path, "alt", "veri.json");

    public void Dispose() => _directory.Dispose();

    [Fact]
    public async Task Creates_then_replaces_file_without_leaving_temporary_files()
    {
        await Write("ilk");
        await Write("ikinci ş");

        Assert.Equal("ikinci ş", await File.ReadAllTextAsync(FilePath, TestContext.Current.CancellationToken));
        Assert.Equal([FilePath], Directory.GetFiles(Path.GetDirectoryName(FilePath)!));
    }

    [Fact]
    public async Task Cancelled_write_keeps_previous_file()
    {
        await Write("geçerli");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            AtomicFileWriter.WriteAsync(FilePath, Encoding.UTF8.GetBytes("yarım"), new CancellationToken(canceled: true)));

        Assert.Equal("geçerli", await File.ReadAllTextAsync(FilePath, TestContext.Current.CancellationToken));
        Assert.Equal([FilePath], Directory.GetFiles(Path.GetDirectoryName(FilePath)!));
    }

    [Fact]
    public async Task Failed_replace_removes_temporary_file()
    {
        // Hedef adında bir klasör varsa yer değiştirme adımı başarısız olur.
        Directory.CreateDirectory(FilePath);

        var error = await Record.ExceptionAsync(() => Write("yeni"));

        Assert.True(error is IOException or UnauthorizedAccessException);
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(FilePath)!));
    }

    private Task Write(string text) => AtomicFileWriter.WriteAsync(
        FilePath, Encoding.UTF8.GetBytes(text), TestContext.Current.CancellationToken);
}
