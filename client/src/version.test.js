import { describe, expect, it } from 'vitest'
import { resolveAppVersion } from './version.js'

describe('application build version', () => {
  it('uses Development when no release version is supplied', () => {
    expect(resolveAppVersion(undefined)).toBe('Development')
    expect(resolveAppVersion('')).toBe('Development')
  })

  it('trims the configured version before displaying it', () => {
    expect(resolveAppVersion(' 0.1.0\n')).toBe('0.1.0')
  })
})
