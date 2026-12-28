namespace ClutterStock.Entities;

/// <summary>What is happening with an item. Stored by name, so renaming a value needs a migration.</summary>
public enum ItemStatus
{
    /// <summary>In daily use</summary>
    InUse,

    /// <summary>Put away, available for use</summary>
    Stored,

    /// <summary>No longer owned: sold, given away or thrown out</summary>
    Disposed
}
