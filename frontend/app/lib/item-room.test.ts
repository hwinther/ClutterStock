import { describe, expect, it } from 'vitest'
import type { ItemResponse } from '~/api/client'
import { getItemRoomId } from './item-room'

describe('getItemRoomId', () => {
  it.each([
    ['an item directly in a room', { roomId: 10, effectiveRoomId: 10 }, 10],
    ['an item inside another item', { roomId: null, parentItemId: 7, effectiveRoomId: 11 }, 11],
    ['an item from an API without effectiveRoomId', { roomId: 10 }, 10],
    ['an item without any room', {}, null],
  ])('%s', (_, item, expected) => {
    expect(getItemRoomId(item as ItemResponse)).toBe(expected)
  })
})
