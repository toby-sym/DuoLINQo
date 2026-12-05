const INDENT = '    '

function allLineStarts(value) {
  const starts = [0]
  for (let index = 0; index < value.length; index++) {
    if (value[index] === '\n') starts.push(index + 1)
  }
  return starts
}

function affectedLineStarts(value, start, end) {
  const starts = allLineStarts(value)
  let firstLineStart = 0
  for (const lineStart of starts) {
    if (lineStart > start) break
    firstLineStart = lineStart
  }
  if (start === end) return [firstLineStart]
  return starts.filter((lineStart) => lineStart >= firstLineStart && lineStart < end)
}

function leadingIndentLength(value, lineStart) {
  if (value[lineStart] === '\t') return 1
  let length = 0
  while (length < INDENT.length && value[lineStart + length] === ' ') length++
  return length
}

function adjustPositionForRemovals(position, removals) {
  let removed = 0
  for (const [lineStart, length] of removals) {
    removed += Math.min(length, Math.max(0, position - lineStart))
  }
  return Math.max(0, position - removed)
}

export function applyCodeIndentation(value, selectionStart, selectionEnd, dedent = false) {
  const start = Math.min(Math.max(selectionStart, 0), value.length)
  const end = Math.min(Math.max(selectionEnd, start), value.length)

  if (!dedent && start === end) {
    return {
      value: value.slice(0, start) + INDENT + value.slice(end),
      selectionStart: start + INDENT.length,
      selectionEnd: start + INDENT.length,
    }
  }

  const lineStarts = affectedLineStarts(value, start, end)
  if (dedent) {
    const removals = new Map(lineStarts
      .map((lineStart) => [lineStart, leadingIndentLength(value, lineStart)])
      .filter(([, length]) => length > 0))
    if (removals.size === 0) return { value, selectionStart: start, selectionEnd: end }

    let nextValue = ''
    for (let index = 0; index < value.length;) {
      const removalLength = removals.get(index)
      if (removalLength) {
        index += removalLength
      } else {
        nextValue += value[index]
        index++
      }
    }
    return {
      value: nextValue,
      selectionStart: adjustPositionForRemovals(start, removals),
      selectionEnd: adjustPositionForRemovals(end, removals),
    }
  }

  const targets = new Set(lineStarts)
  let nextValue = ''
  for (let index = 0; index < value.length; index++) {
    if (targets.has(index)) nextValue += INDENT
    nextValue += value[index]
  }
  return {
    value: nextValue,
    selectionStart: start + lineStarts.filter((lineStart) => lineStart <= start).length * INDENT.length,
    selectionEnd: end + lineStarts.filter((lineStart) => lineStart < end).length * INDENT.length,
  }
}
