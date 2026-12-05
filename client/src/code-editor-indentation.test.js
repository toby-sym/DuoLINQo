import { describe, expect, it } from 'vitest'
import { applyCodeIndentation } from './code-editor-indentation.js'

describe('C# scratchpad indentation', () => {
  it('inserts spaces at a caret and restores the caret after the inserted indent', () => {
    expect(applyCodeIndentation('return 1;', 0, 0)).toEqual({
      value: '    return 1;',
      selectionStart: 4,
      selectionEnd: 4,
    })
  })

  it('indents and dedents selected lines while preserving their selection', () => {
    const source = 'if (ready)\nreturn 1;\nreturn 0;'
    const end = source.indexOf('return 0;')
    const indented = applyCodeIndentation(source, 0, end)

    expect(indented).toEqual({
      value: '    if (ready)\n    return 1;\nreturn 0;',
      selectionStart: 4,
      selectionEnd: end + 8,
    })
    expect(applyCodeIndentation(indented.value, indented.selectionStart, indented.selectionEnd, true))
      .toEqual({ value: source, selectionStart: 0, selectionEnd: end })
  })

  it('dedents one tab or up to four leading spaces on the current line', () => {
    expect(applyCodeIndentation('\treturn 1;', 7, 7, true)).toEqual({
      value: 'return 1;',
      selectionStart: 6,
      selectionEnd: 6,
    })
    expect(applyCodeIndentation('  return 1;', 7, 7, true)).toEqual({
      value: 'return 1;',
      selectionStart: 5,
      selectionEnd: 5,
    })
  })
})
