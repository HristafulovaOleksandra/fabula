export function replaceWord(text: string, start: number, end: number, replacement: string) {
  const original = text.slice(start, end)
  const capitalized = original.length > 0 && original[0] !== original[0].toLowerCase()
  const word = capitalized ? replacement[0].toUpperCase() + replacement.slice(1) : replacement
  return text.slice(0, start) + word + text.slice(end)
}
