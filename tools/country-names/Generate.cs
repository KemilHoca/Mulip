#:property PublishAot=false
#:property RestorePackagesWithLockFile=false
#:property AllowUnsafeBlocks=true

// Ülke adlarını Windows'un içindeki ICU kitaplığından (Unicode CLDR verisi) alır.
// Çalıştırma (Windows): dotnet run tools/country-names/Generate.cs
using System.Runtime.InteropServices;

// ICU'nun listesinde bulunan ama ISO 3166-1'de resmî olmayan kodlar.
string[] unofficial = ["AC", "CP", "CQ", "DG", "EA", "IC", "TA", "XK"];

var codes = new List<string>();
unsafe
{
    for (var list = (nint*)Icu.GetIsoCountries(); *list != 0; list++)
    {
        codes.Add(Marshal.PtrToStringAnsi(*list)!);
    }
}

var lines = codes.Except(unofficial).Order(StringComparer.Ordinal).Select(code => $"{code}\t{Name(code, "tr")}\t{Name(code, "en")}").ToList();
var output = Path.Combine(Directory.GetCurrentDirectory(), "src", "Mulip.Desktop", "Resources", "Countries.tsv");
File.WriteAllText(output, string.Join('\n', lines) + "\n");
Console.WriteLine($"{lines.Count} ülke yazıldı.");

static unsafe string Name(string code, string language)
{
    var buffer = stackalloc char[200];
    var error = 0;
    var length = Icu.GetDisplayCountry($"und_{code}", language, buffer, 200, ref error);
    return error <= 0 && length > 0 ? new string(buffer, 0, length) : throw new InvalidOperationException($"{code}: {error}");
}

internal static partial class Icu
{
    [DllImport("icu.dll", EntryPoint = "uloc_getISOCountries")]
    public static extern nint GetIsoCountries();

    [DllImport("icu.dll", EntryPoint = "uloc_getDisplayCountry", CharSet = CharSet.Ansi)]
    public static extern unsafe int GetDisplayCountry(string locale, string displayLocale, char* country, int capacity, ref int error);
}
