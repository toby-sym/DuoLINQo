export function nextOptionIndex(key, currentIndex, optionCount) {
  if (optionCount < 1) return -1
  if (key === 'Home') return 0
  if (key === 'End') return optionCount - 1

  const delta = key === 'ArrowRight' || key === 'ArrowDown'
    ? 1
    : key === 'ArrowLeft' || key === 'ArrowUp'
      ? -1
      : 0

  if (delta === 0) return -1
  const start = currentIndex < 0 ? 0 : currentIndex
  return (start + delta + optionCount) % optionCount
}
