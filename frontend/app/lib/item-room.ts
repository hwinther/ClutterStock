import type { ItemResponse } from '~/api/client'

/**
 * The room to show an item in. An item inside another item has no `roomId` of its own; the API derives
 * its room as `effectiveRoomId` (missing from an API that is still on the previous release).
 *
 * Only for display: posting it back as `roomId` would take the item out of what it is inside.
 */
export const getItemRoomId = (item: ItemResponse): number | null => item.effectiveRoomId ?? item.roomId ?? null
