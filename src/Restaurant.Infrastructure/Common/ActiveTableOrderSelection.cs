namespace Restaurant.Infrastructure.Common;

/// <summary>
/// Picks one active order per dining table when duplicate Draft/Open rows exist.
/// Rule: newest <c>OpenedAtUtc</c>, then highest <c>Id</c> as tie-breaker
/// (same rule as <c>GetOpenByTableIdAsync</c> / floor list hardening).
/// </summary>
internal static class ActiveTableOrderSelection
{
    public static IReadOnlyDictionary<Guid, T> PickNewestPerTable<T>(
        IEnumerable<T> orders,
        Func<T, Guid> diningTableId,
        Func<T, DateTime> openedAtUtc,
        Func<T, Guid> id,
        Action<Guid, IReadOnlyList<Guid>>? onDuplicates = null)
    {
        var result = new Dictionary<Guid, T>();
        foreach (var group in orders.GroupBy(diningTableId))
        {
            var ranked = group
                .OrderByDescending(openedAtUtc)
                .ThenByDescending(id)
                .ToList();

            if (ranked.Count > 1)
                onDuplicates?.Invoke(group.Key, ranked.Select(id).ToList());

            result[group.Key] = ranked[0];
        }

        return result;
    }
}
