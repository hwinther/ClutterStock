namespace ClutterStock.Domain.Features.Items;

/// <summary>Where an item is. One case or the other, so "both" and "neither" can't be expressed.</summary>
public closed record ItemPlacement;

/// <summary>Directly in a room.</summary>
public sealed record InRoom(int RoomId) : ItemPlacement;

/// <summary>Inside another item.</summary>
public sealed record InItem(int ParentItemId) : ItemPlacement;
