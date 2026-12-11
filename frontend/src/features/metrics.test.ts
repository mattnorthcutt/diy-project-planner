import { describe, expect, it } from 'vitest'
import { difference, percent } from './metrics'

describe('project summary display', () => {
  it('displays an empty plan as zero percent', () => expect(percent({ total: 0, completed: 0 })).toBe(0))
  it('rounds progress to a whole percent', () => expect(percent({ total: 3, completed: 2 })).toBe(67))
  it('compares decimal line totals to cent precision', () => expect(difference(0.3, 0.1)).toBe(0.2))
})
