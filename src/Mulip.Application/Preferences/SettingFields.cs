using System.Reflection;
using Mulip.Application.Storage;
using Mulip.Core.Playback;
using Mulip.Core.Preferences;

namespace Mulip.Application.Preferences;

/// <summary>
/// Tercihleri tek tek ayarlara böler (ör. <c>Theme</c>, <c>Audio.CrossfadeSeconds</c>). Birleştirme her ayarı kendi
/// değişme zamanıyla karşılaştırır (Belge 03 §14).
/// </summary>
internal static class SettingFields
{
    private static readonly HashSet<Type> Groups =
        [typeof(AudioSettings), typeof(LibraryViewSettings), typeof(StatisticsBoard), typeof(HomeLayout)];

    public static IReadOnlyList<SettingField> All { get; } =
    [
        .. Settable(typeof(AppPreferences)).Where(property => property.Name != nameof(AppPreferences.ChangedAt))
            .SelectMany(property => Groups.Contains(property.PropertyType)
                ? Settable(property.PropertyType).Select(inner => new SettingField($"{property.Name}.{inner.Name}", property, inner))
                : [new SettingField(property.Name, property, null)]),
    ];

    /// <summary>Değişen ayarlara zaman yazar.</summary>
    public static AppPreferences Stamp(AppPreferences before, AppPreferences after, DateTimeOffset now)
    {
        var changed = All.Where(field => !ContentComparer.AreSame(field.Get(before), field.Get(after))).ToList();
        if (changed.Count == 0)
        {
            return after;
        }

        var times = new Dictionary<string, DateTimeOffset>(before.ChangedAt ?? new Dictionary<string, DateTimeOffset>());
        changed.ForEach(field => times[field.Key] = now);
        return after with { ChangedAt = times };
    }

    private static IEnumerable<PropertyInfo> Settable(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(property => property.CanWrite);
}

internal sealed class SettingField(string key, PropertyInfo property, PropertyInfo? inner)
{
    private static readonly MethodInfo Clone = typeof(object).GetMethod("MemberwiseClone", BindingFlags.NonPublic | BindingFlags.Instance)!;

    public string Key => key;

    public object? Get(AppPreferences preferences) =>
        inner is null ? property.GetValue(preferences) : inner.GetValue(property.GetValue(preferences));

    public AppPreferences With(AppPreferences preferences, object? value)
    {
        var result = preferences with { };
        if (inner is not null)
        {
            var group = Clone.Invoke(property.GetValue(preferences), null);
            inner.SetValue(group, value);
            value = group;
        }

        property.SetValue(result, value);
        return result;
    }
}
