import { describe, expect, it } from 'vitest'
import {
  collectionPath,
  highlightsOf,
  moveItem,
  sharedCollectionPath,
  sharedCollectionWorkPath,
  toggleHighlight
} from '../app/utils/collections'

describe('collection paths', () => {
  it('builds public and shared addresses', () => {
    expect(collectionPath('mira', 'night-walks')).toBe('/@mira/c/night-walks')
    expect(sharedCollectionPath('abc')).toBe('/sc/abc')
    expect(sharedCollectionWorkPath('abc', 'blue-hour')).toBe('/sc/abc/blue-hour')
  })
})

describe('highlights', () => {
  it('picks the featured works in their order, at most three', () => {
    const works = [
      { id: 'd', featuredOrder: null }, { id: 'b', featuredOrder: 2 }, { id: 'a', featuredOrder: 1 },
      { id: 'c', featuredOrder: 3 }, { id: 'x', featuredOrder: 4 }
    ]
    expect(highlightsOf(works).map(w => w.id)).toEqual(['a', 'b', 'c'])
    expect(highlightsOf([{ featuredOrder: null }])).toEqual([])
  })

  it('adds and removes highlights and refuses a fourth', () => {
    expect(toggleHighlight(['a', 'b'], 'c', true)).toEqual(['a', 'b', 'c'])
    expect(toggleHighlight(['a', 'b', 'c'], 'd', true)).toBeNull()
    expect(toggleHighlight(['a', 'b'], 'a', true)).toEqual(['a', 'b'])
    expect(toggleHighlight(['a', 'b'], 'a', false)).toEqual(['b'])
  })
})

describe('moveItem', () => {
  it('moves an item by one place and keeps the original untouched', () => {
    const list = ['a', 'b', 'c']
    expect(moveItem(list, 1, -1)).toEqual(['b', 'a', 'c'])
    expect(moveItem(list, 1, 1)).toEqual(['a', 'c', 'b'])
    expect(list).toEqual(['a', 'b', 'c'])
  })

  it('stays the same at the borders', () => {
    const list = ['a', 'b']
    expect(moveItem(list, 0, -1)).toBe(list)
    expect(moveItem(list, 1, 1)).toBe(list)
    expect(moveItem(list, 5, -1)).toBe(list)
  })
})
