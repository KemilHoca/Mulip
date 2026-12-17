using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;

namespace Mulip.Application.Storage;

/// <summary>
/// İki kaydın içeriğini karşılaştırır. Kayıtların kendi eşitliği, listeleri içeriğine göre değil nesne olarak
/// karşılaştırdığı için dosyadan okunan iki aynı kayıt farklı görünürdü.
/// </summary>
internal static class ContentComparer
{
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> Properties = [];

    public static bool AreSame(object? left, object? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null)
        {
            return false;
        }

        if (left is IReadOnlyDictionary<string, string> first && right is IReadOnlyDictionary<string, string> second)
        {
            return first.Count == second.Count && first.All(pair => second.TryGetValue(pair.Key, out var value) && value == pair.Value);
        }

        if (left is IEnumerable and not string)
        {
            return right is IEnumerable other && AreSameLists((IEnumerable)left, other);
        }

        var type = left.GetType();
        return type == right.GetType()
            && (type.IsClass && type.Namespace?.StartsWith("Mulip.", StringComparison.Ordinal) == true
                ? Properties.GetOrAdd(type, Read).All(property => AreSame(property.GetValue(left), property.GetValue(right)))
                : left.Equals(right));
    }

    private static bool AreSameLists(IEnumerable left, IEnumerable right)
    {
        var (first, second) = (left.Cast<object?>().ToList(), right.Cast<object?>().ToList());
        return first.Count == second.Count && first.Zip(second).All(pair => AreSame(pair.First, pair.Second));
    }

    private static PropertyInfo[] Read(Type type) =>
        [.. type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(property => property.GetIndexParameters().Length == 0)];
}
