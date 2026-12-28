using ClutterStock.Domain.Abstractions;

namespace ClutterStock.Domain.Features.Items.UpdateItem;

/// <summary>The requested parent is the item itself or something inside it.</summary>
/// <param name="Id">The item that was to be moved.</param>
public sealed record ContainmentCycle(int Id);

/// <summary>Like <see cref="UpdateOutcome{T}" />, or <see cref="ContainmentCycle" />.</summary>
public union UpdateItemOutcome(PlacedItem, EntityNotFound, MissingReference, ContainmentCycle);
