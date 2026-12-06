import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { describe, expect, it } from 'vitest'

const css = readFileSync(resolve(process.cwd(), 'src/styles.css'), 'utf8')
function parseRules(source) {
  return source.split('}').flatMap((block) => {
    const open = block.lastIndexOf('{')
    if (open < 0) return []
    return [{
      selectors: block.slice(0, open).split(',').map((selector) => selector.trim()),
      body: block.slice(open + 1),
    }]
  })
}

function mediaContents(query) {
  const start = css.indexOf(query)
  const open = css.indexOf('{', start)
  let depth = 0
  for (let index = open; index < css.length; index += 1) {
    if (css[index] === '{') depth += 1
    if (css[index] === '}') depth -= 1
    if (depth === 0) return css.slice(open + 1, index)
  }
  return ''
}

const rules = parseRules(css)
const desktopRules = parseRules(css.slice(0, css.indexOf('@media')))
const mobileRules = parseRules(mediaContents('@media (max-width: 700px)'))

function declarationValue(ruleSet, selector, property) {
  const rule = ruleSet.findLast((candidate) => candidate.selectors.includes(selector) && new RegExp(`(?:^|;)\\s*${property}\\s*:`).test(candidate.body))
  return rule?.body.match(new RegExp(`(?:^|;)\\s*${property}\\s*:\\s*([^;]+)`))?.[1].trim() || null
}

function declarationColor(selector) {
  const value = declarationValue(rules, selector, 'color')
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
  ['.resume-card p', ['#fffefa']],
  ['.resume-card p b', ['#fffefa']],
  ['.resume-card h2 em', ['#fffefa']],
  ['.recent-practice h2', ['#fffefa']],
  ['.recent-count', ['#fffefa']],
  ['.recent-empty', ['#fffefa']],
  ['.attempt-status', ['#fffefa']],
  ['.attempt-status.incorrect', ['#fffefa']],
  ['.attempt-status.reviewed', ['#fffefa']],
  ['.attempt-status.unreviewed', ['#fffefa']],
  ['.attempt-summary small', ['#fffefa']],
  ['.attempt-hints', ['#fffefa']],
  ['.attempt-review > p', ['#fffefa']],
  ['.attempt-answer > b', ['#fffefa']],
  ['.attempt-answer p', ['#fffefa']],
  ['.attempt-answer pre', ['#f2f4ef']],
  ['.topic-tile small', ['#e0f1e8', '#f9e8df', '#ebe8f7', '#f8f0d7']],
  ['.text-button', ['#fffefa']],
  ['.custom-link', ['#fffefa']],
  ['.picker-title button', ['#fafbf7']],
  ['.picker-panel > p', ['#fafbf7']],
  ['.picker-panel > .picker-empty-state', ['#fafbf7']],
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

const mobileReadableFontSizes = [
  ['.hero-notes small', 12],
  ['.auth-card > p', 13],
  ['.auth-form input', 16],
  ['.welcome-row > div:first-child > p', 12],
  ['.play-panel > p', 12],
  ['.resume-card p', 14],
  ['.recent-empty', 14],
  ['.attempt-summary b', 14],
  ['.attempt-summary small', 12],
  ['.attempt-hints', 12],
  ['.attempt-review > p', 14],
  ['.attempt-answer p', 14],
  ['.attempt-review > p.history-retry-note', 13],
  ['.topic-tile b', 12],
  ['.topic-tile small', 12],
  ['.topic-chip', 12],
  ['.difficulty-chip', 12],
  ['.bottom-strip p span', 11],
  ['.option-card', 14],
  ['.question-prompt', 14],
  ['.code-block', 12],
  ['.code-workspace textarea', 16],
  ['.kind-label', 12],
  ['.hint-button', 13],
  ['.hint-list p', 13],
  ['.feedback-heading b', 13],
  ['.feedback-heading small', 11],
  ['.feedback-card > p', 13],
  ['.review-checklist > div', 12],
  ['.reference-code', 12],
  ['.editor-note', 12],
  ['.draft-save-status', 11],
  ['.secondary-button', 12],
  ['.next-note', 12],
  ['.level-picker b', 12],
  ['.level-picker small', 12],
  ['.picker-panel > .picker-empty-state', 12],
  ['.complete-summary span', 10],
  ['.stat-description small', 10],
]

const mobileTouchTargets = [
  '.primary-button',
  '.secondary-button',
  '.review-button',
  '.option-card',
  '.hint-button',
  '.back-button',
  '.signout-button',
  '.auth-tabs button',
  '.auth-form input',
  '.text-button',
  '.picker-topics label',
  '.level-picker label',
  '.picker-title button',
  '.toast button',
  '.recent-attempt summary',
  '.history-retry',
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

  it('keeps large heading accents above the 3:1 WCAG AA threshold', () => {
    const backgrounds = ['#f4f3ee', '#e0f1e8', '#ebe8f7', '#f9e8df', '#f8f0d7', '#fffefa']
    const selectors = ['.hero-copy h1 em', '.welcome-row h1 em', '.complete-layout h1 em']
    const failures = []
    for (const selector of selectors) {
      const foreground = declarationColor(selector)
      if (!foreground?.startsWith('#')) {
        failures.push(`${selector}: no supported text color found`)
        continue
      }
      for (const background of backgrounds) {
        const ratio = contrastRatio(foreground, background)
        if (ratio < 3) failures.push(`${selector}: ${ratio.toFixed(2)}:1 on ${background}`)
      }
    }
    expect(failures).toEqual([])
  })

  it('keeps phone practice text large enough to read comfortably', () => {
    const failures = []
    for (const [selector, minimum] of mobileReadableFontSizes) {
      const value = declarationValue(mobileRules, selector, 'font-size')
      const size = Number.parseFloat(value || '')
      if (!value?.endsWith('px') || Number.isNaN(size) || size < minimum) {
        failures.push(`${selector}: ${value || 'missing'} (needs at least ${minimum}px)`)
      }
    }
    expect(failures).toEqual([])
  })

  it('wraps prompt and reference code inside phone-width cards', () => {
    for (const selector of ['.code-block', '.reference-code']) {
      expect(declarationValue(mobileRules, selector, 'white-space')).toBe('pre-wrap')
      expect(declarationValue(mobileRules, selector, 'overflow-wrap')).toBe('anywhere')
    }
  })

  it('wraps long answer-choice tokens inside phone-width cards', () => {
    const choiceText = '.option-card > span:not(.option-key)'
    expect(declarationValue(mobileRules, choiceText, 'min-width')).toBe('0')
    expect(declarationValue(mobileRules, choiceText, 'overflow-wrap')).toBe('anywhere')
  })

  it('gives the desktop code editor readable text and room for a method body', () => {
    const font = declarationValue(desktopRules, '.code-workspace textarea', 'font')
    const fontSize = Number.parseFloat(font || '')
    const minHeight = declarationValue(desktopRules, '.code-workspace textarea', 'min-height')
    expect(fontSize).toBeGreaterThanOrEqual(14)
    expect(Number.parseFloat(minHeight || '')).toBeGreaterThanOrEqual(180)
  })

  it('keeps core phone controls at least 44 pixels tall', () => {
    const failures = []
    for (const selector of mobileTouchTargets) {
      const value = declarationValue(mobileRules, selector, 'min-height')
      const size = Number.parseFloat(value || '')
      if (!value?.endsWith('px') || Number.isNaN(size) || size < 44) {
        failures.push(`${selector}: ${value || 'missing'} (needs at least 44px)`)
      }
    }
    expect(failures).toEqual([])
  })

  it('gives compact close controls a 44 pixel phone tap width', () => {
    const failures = ['.picker-title button', '.toast button'].filter((selector) => {
      const value = declarationValue(mobileRules, selector, 'min-width')
      return !value?.endsWith('px') || Number.parseFloat(value) < 44
    })
    expect(failures).toEqual([])
  })
})
