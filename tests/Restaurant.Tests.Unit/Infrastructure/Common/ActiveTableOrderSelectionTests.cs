using Restaurant.Infrastructure.Common;

namespace Restaurant.Tests.Unit.Infrastructure.Common;

public sealed class ActiveTableOrderSelectionTests
{
    private sealed record Row(Guid Id, Guid DiningTableId, DateTime OpenedAtUtc, string Number);

    [Fact]
    public void PickNewestPerTable_keeps_single_order_unchanged()
    {
        var tableId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var rows = new[]
        {
            new Row(orderId, tableId, DateTime.UtcNow, "SO-1"),
        };

        var map = ActiveTableOrderSelection.PickNewestPerTable(
            rows,
            r => r.DiningTableId,
            r => r.OpenedAtUtc,
            r => r.Id);

        Assert.Single(map);
        Assert.Equal(orderId, map[tableId].Id);
    }

    [Fact]
    public void PickNewestPerTable_prefers_newest_OpenedAtUtc()
    {
        var tableId = Guid.NewGuid();
        var olderId = Guid.NewGuid();
        var newerId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var rows = new[]
        {
            new Row(olderId, tableId, now.AddMinutes(-10), "SO-OLD"),
            new Row(newerId, tableId, now, "SO-NEW"),
        };

        var map = ActiveTableOrderSelection.PickNewestPerTable(
            rows,
            r => r.DiningTableId,
            r => r.OpenedAtUtc,
            r => r.Id);

        Assert.Equal(newerId, map[tableId].Id);
        Assert.Equal("SO-NEW", map[tableId].Number);
    }

    [Fact]
    public void PickNewestPerTable_uses_Id_as_tie_breaker()
    {
        var tableId = Guid.NewGuid();
        var opened = DateTime.UtcNow;
        var lowId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var highId = Guid.Parse("00000000-0000-0000-0000-0000000000ff");
        var rows = new[]
        {
            new Row(lowId, tableId, opened, "SO-LOW"),
            new Row(highId, tableId, opened, "SO-HIGH"),
        };

        var map = ActiveTableOrderSelection.PickNewestPerTable(
            rows,
            r => r.DiningTableId,
            r => r.OpenedAtUtc,
            r => r.Id);

        Assert.Equal(highId, map[tableId].Id);
    }

    [Fact]
    public void PickNewestPerTable_invokes_callback_only_for_duplicates()
    {
        var tableA = Guid.NewGuid();
        var tableB = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var rows = new[]
        {
            new Row(Guid.NewGuid(), tableA, now.AddMinutes(-1), "A1"),
            new Row(Guid.NewGuid(), tableA, now, "A2"),
            new Row(Guid.NewGuid(), tableB, now, "B1"),
        };

        var reported = new List<(Guid TableId, int Count)>();
        _ = ActiveTableOrderSelection.PickNewestPerTable(
            rows,
            r => r.DiningTableId,
            r => r.OpenedAtUtc,
            r => r.Id,
            onDuplicates: (tableId, ids) => reported.Add((tableId, ids.Count)));

        Assert.Single(reported);
        Assert.Equal(tableA, reported[0].TableId);
        Assert.Equal(2, reported[0].Count);
    }
}
