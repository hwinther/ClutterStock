using System.Text.Json;
using ClutterStock.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClutterStock.Infrastructure.Database.Configurations;

public class ItemConfiguration : IEntityTypeConfiguration<Item>
{
    public void Configure(EntityTypeBuilder<Item> builder)
    {
        builder.ToTable("Item",
                        static table =>
                        {
                            table.HasCheckConstraint("CK_Item_Placement", "num_nonnulls(\"RoomId\", \"ParentItemId\") = 1");
                            table.HasCheckConstraint("CK_Item_NotInsideItself", "\"ParentItemId\" <> \"Id\"");
                            table.HasCheckConstraint("CK_Item_Quantity", "\"Quantity\" > 0");
                        });

        builder.HasKey(static e => e.Id);

        builder.Property(static e => e.Name)
               .IsRequired()
               .HasMaxLength(200);

        builder.Property(static e => e.Description)
               .HasMaxLength(2000);

        builder.Property(static e => e.Category)
               .HasMaxLength(100);

        builder.Property(static e => e.Notes)
               .HasMaxLength(2000);

        // The defaults are for rows that existed before these columns, and for the previous release,
        // which still inserts without them during a rolling update.
        builder.Property(static e => e.Status)
               .HasConversion<string>()
               .HasMaxLength(20)
               .HasDefaultValue(ItemStatus.InUse);

        builder.Property(static e => e.Quantity)
               .HasDefaultValue(1);

        // jsonb: searchable with @> and indexable with GIN when a search needs it.
        builder.Property(static e => e.Attributes)
               .HasColumnType("jsonb")
               .HasConversion(static attributes => JsonSerializer.Serialize(attributes, JsonSerializerOptions.Default),
                              static json => JsonSerializer.Deserialize<Dictionary<string, string>>(json, JsonSerializerOptions.Default)!,
                              new ValueComparer<Dictionary<string, string>>(static (left, right) => HaveSamePairs(left, right),
                                                                            static attributes => attributes.Count,
                                                                            static attributes => new Dictionary<string, string>(attributes)))
               .HasDefaultValueSql("'{}'::jsonb")
               .IsRequired();

        builder.Property(static e => e.CreatedAtUtc)
               .IsRequired();

        builder.Property(static e => e.UpdatedAtUtc);

        // No cascade: deleting an item, or the room it is in, must not take its contents along.
        builder.HasOne(static e => e.ParentItem)
               .WithMany(static e => e.Contents)
               .HasForeignKey(static e => e.ParentItemId)
               .OnDelete(DeleteBehavior.NoAction);
    }

    private static bool HaveSamePairs(Dictionary<string, string>? left, Dictionary<string, string>? right) =>
        ReferenceEquals(left, right)
        || (left is not null && right is not null && left.Count == right.Count && !left.Except(right).Any());
}