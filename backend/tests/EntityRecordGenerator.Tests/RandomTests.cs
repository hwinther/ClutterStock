using ClutterStock.Entities.SeedData;

namespace EntityRecordGenerator.Tests;

public static class RandomTests
{
    [Fact]
    public static void Test()
    {
        var a = new Item
        {
            Id = 0,
            Attributes = [],
#if MSSQL
                RowVersion = [],
#endif
            Category = "test",
            CreatedAtUtc = DateTime.UtcNow,
            Description = "desc",
            Name = "name",
            Notes = null,
            Quantity = 1,
            RoomId = 100,
            Status = ClutterStock.Entities.ItemStatus.InUse,
            UpdatedAtUtc = DateTime.UtcNow
        };

        var b = a with
        {
            Id = 2
        };

        ClutterStock.Entities.Item itemEntity = b;

        // Convert entity → record (implicit operator), then use record's 'with'
        Item itemRecord = itemEntity;
        var test2 = itemRecord with
        {
            Id = 100
        };

        var test3 = Item.CreateWithExampleValues() with
        {
            Notes = "notes"
        };

        Assert.Equal(100, test2.Id);
        Assert.Equal(itemEntity.Name, test2.Name);
        Assert.Equal("notes", test3.Notes);
        Assert.NotNull(test3.Name);
        Assert.Empty(test3.Attributes);
    }
}