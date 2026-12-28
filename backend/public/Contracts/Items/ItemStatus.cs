using System.Text.Json.Serialization;

namespace ClutterStock.Contracts.Items;

/// <summary>What is happening with an item.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ItemStatus>))]
public enum ItemStatus
{
    /// <summary>In daily use.</summary>
    InUse,

    /// <summary>Put away, available for use.</summary>
    Stored,

    /// <summary>No longer owned: sold, given away or thrown out.</summary>
    Disposed
}
