import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { describe, expect, it } from 'vitest'

const css = readFileSync(resolve(process.cwd(), 'src/styles.css'), 'utf8')
const rules = css.split('}').flatMap((block) => {
  const open = block.lastIndexOf('{')
  if (open < 0) return []
  return [{
    selectors: block.slice(0, open).split(',').map((selector) => selector.trim()),
    body: block.slice(open + 1),
  }]
})

function declarationColor(selector) {
  const rule = rules.findLast((candidate) => candidate.selectors.includes(selector) && /(?:^|;)\s*color\s*:/.test(candidate.body))
  const value = rule?.body.match(/(?:^|;)\s*color\s*:\s*([^;]+)/)?.[1].trim()
  if (!value) return null
  const variable = value.match(/^var\((--[\w-]+)\)$/)
  if (!variable) return value === 'white' ? '#ffffff' : value

  const root = rules.find((candidate) => candidate.selectors.includes(':root'))?.body || ''
  return root.match(new RegExp(`${variable[1]}\\s*:\\s*(#[0-9a-fA-F]{6})`))?.[1] || null
}

function luminance(hex) {
  const rgb = [1, 3, 5].map((index) => Number.parseInt(hex.slice(index, index + 2), 16) / 255)
  const linear = rgb.map((value) => value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4)
  return 0.2126 * linear[0] + 0.7152 * linear[1] + 0.0722 * linear[2]
}

function contrastRatio(foreground, background) {
  const high = Math.max(luminance(foreground), luminance(background))
  const low = Math.min(luminance(foreground), luminance(background))
  return (high + 0.05) / (low + 0.05)
}

const textColorPairs = [
  ['.header-email', ['#f4f3ee']],
  ['.site-footer', ['#f4f3ee']],
  ['.hero-lead', ['#f4f3ee']],
  ['.hero-notes small', ['#f4f3ee']],
  ['.hero-footnote', ['#f4f3ee']],
  ['.mini-label', ['#fffefa']],
  ['.progress-panel-head .mini-label', ['#19242b']],
  ['.csharp-badge', ['#eff3ea']],
  ['.auth-card > p', ['#fffefa']],
  ['.auth-tabs button', ['#f2f3ef']],
  ['.auth-form input::placeholder', ['#ffffff']],
  ['.password-label span', ['#fffefa']],
  ['.account-foot', ['#fffefa']],
  ['.welcome-row > div:first-child > p', ['#f4f3ee']],
  ['.welcome-stamp', ['#f4f3ee']],
  ['.play-panel-top', ['#fffefa']],
  ['.session-size', ['#fffefa']],
  ['.play-panel > p', ['#fffefa']],
  ['.topic-tile small', ['#e0f1e8', '#f9e8df', '#ebe8f7', '#f8f0d7']],
  ['.text-button', ['#fffefa']],
  ['.custom-link', ['#fffefa']],
  ['.picker-title button', ['#fafbf7']],
  ['.picker-panel > p', ['#fafbf7']],
  ['.picker-topics label', ['#ffffff']],
  ['.level-picker legend', ['#ffffff']],
  ['.level-picker small', ['#ffffff']],
  ['.back-button', ['#f4f3ee']],
  ['.session-counter', ['#f4f3ee']],
  ['.session-counter > span', ['#f4f3ee']],
  ['.session-counter small', ['#f4f3ee']],
  ['.sparse-note', ['#fffefa']],
  ['.difficulty-chip', ['#f2f2ed']],
  ['.kind-label', ['#fffefa']],
  ['.question-prompt', ['#fffefa']],
  ['.code-language', ['#18242c']],
  ['.option-card', ['#ffffff']],
  ['.option-key', ['#f0f1ec']],
  ['.editor-heading', ['#fbfcf8']],
  ['.editor-heading > span:last-child', ['#fbfcf8']],
  ['.code-workspace textarea::placeholder', ['#fbfcf8']],
  ['.editor-note', ['#fbfcf8']],
  ['.draft-save-status', ['#fbfcf8']],
  ['.draft-save-status.pending', ['#fbfcf8']],
  ['.draft-save-status.error', ['#fbfcf8']],
  ['.hint-button', ['#fffefa']],
  ['.hint-button small', ['#fffefa']],
  ['.hint-list p', ['#f5f6ee']],
  ['.hint-list p span', ['#f5f6ee']],
  ['.feedback-icon', ['#dcefe3']],
  ['.feedback-learn .feedback-icon', ['#f8e6de']],
  ['.feedback-open .feedback-icon', ['#e9e5f7']],
  ['.feedback-heading small', ['#f3f9f4', '#fff8f4', '#faf9fe']],
  ['.feedback-card > p', ['#f3f9f4', '#fff8f4', '#faf9fe']],
  ['.review-checklist > span', ['#fffefa']],
  ['.reference-label', ['#f9fcf8']],
  ['.review-button', ['#3f725d']],
  ['.secondary-button', ['#fffefa']],
  ['.next-note', ['#fffefa']],
  ['.session-footer-note', ['#f4f3ee']],
  ['.complete-lead', ['#f4f3ee']],
  ['.complete-summary span', ['#fffefa']],
  ['.progress-panel > p', ['#19242b']],
  ['.stat-description small', ['#19242b']],
  ['.progress-panel-foot', ['#19242b']],
  ['.form-error', ['#fff1ed']],
  ['.toast', ['#f7fcf7']],
  ['.toast-error', ['#fff7f4']],
  ['.toast button', ['#f7fcf7']],
]

describe('accessible text contrast', () => {
  it('keeps key labels, instructions, feedback, and controls at WCAG AA contrast', () => {
    const failures = []
    for (const [selector, backgrounds] of textColorPairs) {
      const foreground = declarationColor(selector)
      if (!foreground?.startsWith('#')) {
        failures.push(`${selector}: no supported text color found`)
        continue
      }
      for (const background of backgrounds) {
        const ratio = contrastRatio(foreground, background)
        if (ratio < 4.5) failures.push(`${selector}: ${ratio.toFixed(2)}:1 on ${background}`)
      }
    }
    expect(failures).toEqual([])
  })
})
