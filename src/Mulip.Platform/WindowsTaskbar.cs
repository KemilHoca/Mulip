using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Mulip.Platform;

/// <summary>
/// Başlat menüsünde kısayolu olan programda Windows, görev çubuğunda pencerenin simgesi yerine kısayolunkini gösterir; seçilen
/// vurgu rengi görünmez (28.12.2026'da kurulu sürümde görüldü). Pencereye ayrı bir kimlik verilince kendi simgesi görünür.
/// Çubuğa sabitlenen simge, kapalıyken program dosyasınınkidir.
/// </summary>
[SupportedOSPlatform("windows")]
internal static unsafe partial class WindowsTaskbar
{
    private const string AppId = "KemilHoca.Mulip";
    private const ushort WideString = 31;

    /// <summary>AppUserModel özelliklerinin ortak kimliği; tek tek özellikler numarayla ayrılır (propkey.h).</summary>
    private static readonly Guid AppUserModel = new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");

    /// <summary>Başarısız olursa yalnız simge eskisi gibi kalır.</summary>
    public static void ShowWindowIcon(nint window, string program)
    {
        if (SHGetPropertyStoreForWindow(window, new Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), out var store) < 0)
        {
            return;
        }

        try
        {
            // Çubuğa sabitlenince bunlar kullanılır. Simge yolu (3) yazılmaz: yazılınca Windows pencerenin simgesini göstermiyor.
            Set(store, 2, $"\"{program}\"");
            Set(store, 4, "Mulip");
            Set(store, 5, AppId);
        }
        finally
        {
            Marshal.Release(store);
        }
    }

    private static void Set(nint store, uint property, string value)
    {
        var key = new PropertyKey { Group = AppUserModel, Id = property };
        fixed (char* text = value)
        {
            // Windows değeri kopyalar; metin çağrıdan sonra gerekmez.
            var variant = new PropertyVariant { Type = WideString, Text = text };
            var setValue = (delegate* unmanaged[Stdcall]<nint, PropertyKey*, PropertyVariant*, int>)(*(void***)store)[6];
            _ = setValue(store, &key, &variant);
        }
    }

    [LibraryImport("shell32.dll")]
    private static partial int SHGetPropertyStoreForWindow(nint window, in Guid type, out nint store);

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid Group;
        public uint Id;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyVariant
    {
        public ushort Type;
        public ushort Reserved1;
        public ushort Reserved2;
        public ushort Reserved3;
        public char* Text;
        public nint Rest;
    }
}
