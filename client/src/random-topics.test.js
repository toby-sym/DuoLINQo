import { describe, expect, it } from 'vitest'
import { chooseRandomTopics } from './random-topics.js'

describe('random topic selection', () => {
  it('returns the requested number without changing the available topics', () => {
    const topics = ['linq', 'methods', 'interfaces', 'foundations']

    const selected = chooseRandomTopics(topics, 2, () => 0.5)

    expect(selected).toHaveLength(2)
    expect(new Set(selected).size).toBe(2)
    expect(topics).toEqual(['linq', 'methods', 'interfaces', 'foundations'])
  })

  it('gives each topic pair equal weight across all four-topic Fisher-Yates outcomes', () => {
    const topics = ['linq', 'methods', 'interfaces', 'foundations']
    const bounds = [4, 3, 2]
    const pairCounts = new Map()

    for (let firstSwap = 0; firstSwap < 4; firstSwap++) {
      for (let secondSwap = 0; secondSwap < 3; secondSwap++) {
        for (let thirdSwap = 0; thirdSwap < 2; thirdSwap++) {
          const swaps = [firstSwap, secondSwap, thirdSwap]
          let step = 0
          const selectedPair = chooseRandomTopics(topics, 2, () => (swaps[step] + 0.5) / bounds[step++])
            .sort()
            .join('|')
          pairCounts.set(selectedPair, (pairCounts.get(selectedPair) || 0) + 1)
        }
      }
    }

    expect(pairCounts.size).toBe(6)
    expect([...pairCounts.values()]).toEqual([4, 4, 4, 4, 4, 4])
  })
})
