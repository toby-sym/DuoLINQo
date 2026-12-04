import { describe, expect, it } from 'vitest'
import { nextOptionIndex } from './option-keyboard.js'

describe('answer choice keyboard navigation', () => {
  it('moves forward and backward with wraparound', () => {
    expect(nextOptionIndex('ArrowDown', 1, 4)).toBe(2)
    expect(nextOptionIndex('ArrowRight', 3, 4)).toBe(0)
    expect(nextOptionIndex('ArrowUp', 0, 4)).toBe(3)
    expect(nextOptionIndex('ArrowLeft', 2, 4)).toBe(1)
  })

  it('supports Home and End and ignores unrelated keys', () => {
    expect(nextOptionIndex('Home', 2, 4)).toBe(0)
    expect(nextOptionIndex('End', 1, 4)).toBe(3)
    expect(nextOptionIndex('Enter', 1, 4)).toBe(-1)
    expect(nextOptionIndex('ArrowDown', 0, 0)).toBe(-1)
  })
})
