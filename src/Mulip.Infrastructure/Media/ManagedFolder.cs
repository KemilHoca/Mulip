namespace Mulip.Infrastructure.Media;

/// <summary>Mulip'in UUID ile adlandırdığı dosyaların klasörü. Başka adlı dosyalara dokunmaz.</summary>
internal sealed class ManagedFolder(string folder, string extension)
{
    public string PathOf(Guid id) => Path.Combine(folder, $"{id:D}{extension}");

    /// <summary>Hazır dosyayı önce diske indirir, sonra kalıcı adına taşır.</summary>
    public void Commit(string workFile, Guid id)
    {
        Directory.CreateDirectory(folder);
        using (var stream = new FileStream(workFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            stream.Flush(flushToDisk: true);
        }

        File.Move(workFile, PathOf(id), overwrite: true);
    }

    public void Save(Guid id, byte[] content)
    {
        Directory.CreateDirectory(folder);
        var temporary = $"{PathOf(id)}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temporary, content);
            Commit(temporary, id);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    public bool Delete(Guid id)
    {
        try
        {
            File.Delete(PathOf(id));
            return true;
        }
        catch (DirectoryNotFoundException)
        {
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public IReadOnlyList<Guid> List() => Directory.Exists(folder)
        ? [.. Directory.EnumerateFiles(folder, $"*{extension}")
            .Select(file => Guid.TryParseExact(Path.GetFileName(file)[..^extension.Length], "D", out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)]
        : [];
}

/// <summary>Dönüştürme sırasında kullanılan geçici klasör.</summary>
internal sealed class WorkFolder(string folder)
{
    public string Create(string extension)
    {
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, $"{Guid.NewGuid():N}{extension}");
    }

    public void Clear()
    {
        if (!Directory.Exists(folder))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(folder))
        {
            if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(file), "N", out _))
            {
                continue;
            }

            try
            {
                File.Delete(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Önceki çalışmadan kalan bir süreç tutuyor olabilir; sonraki açılışta yeniden denenir.
            }
        }
    }
}
