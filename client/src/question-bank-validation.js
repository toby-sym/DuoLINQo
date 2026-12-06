import Ajv2020 from 'ajv/dist/2020.js'
import schema from './question-bank.schema.json' with { type: 'json' }

const validator = new Ajv2020({ allErrors: true, strict: true, strictRequired: false }).compile(schema)

function normalize(value) {
  return value.toLocaleLowerCase('en').replace(/[^a-z0-9]/g, '')
}

function normalizeChoice(value) {
  return value.trim().replace(/\s+/g, ' ')
}

function repeatsAnswerWords(hint, answer) {
  const answerWords = answer.toLocaleLowerCase('en').match(/[a-z0-9]+/g) || []
  const hintWords = hint.toLocaleLowerCase('en').match(/[a-z0-9]+/g) || []
  if (answerWords.length === 0) {
    const symbol = answer.trim().toLocaleLowerCase('en')
    if (symbol.length < 2 || /[a-z0-9]/i.test(symbol)) return false
    const normalizedHint = hint.toLocaleLowerCase('en')
    let matchIndex = normalizedHint.indexOf(symbol)
    while (matchIndex >= 0) {
      const before = normalizedHint[matchIndex - 1] || ''
      const after = normalizedHint[matchIndex + symbol.length] || ''
      if (!/[a-z0-9]/i.test(before) && !/[a-z0-9]/i.test(after)) return true
      matchIndex = normalizedHint.indexOf(symbol, matchIndex + 1)
    }
    return false
  }
  if (answerWords.length === 1 && answerWords[0].length === 1 && !/^\d+$/.test(answerWords[0])) return false
  for (let index = 0; index <= hintWords.length - answerWords.length; index++) {
    if (answerWords.every((word, wordIndex) => hintWords[index + wordIndex] === word)) return true
  }
  return false
}

function normalizeQuestionCode(question) {
  if (!question.code?.trim()) return normalize(question.prompt)
  const code = question.code.replace(/\r\n?/g, '\n').trim()
  return question.type === 'fill-blank' ? code.replace(/_{3,}/g, '___') : code
}

function questionContentFingerprint(question) {
  const correctAnswer = question.type === 'write-method'
    ? question.referenceSolution.trim()
    : question.options.find((option) => option.id === question.correctOptionId)?.text.trim() || ''
  const referenceCases = [...(question.referenceCases || [])]
    .sort((left, right) => (left.name < right.name ? -1 : left.name > right.name ? 1 : 0))
    .map(({ name, input, expected }) => ({ name, input, expected }))
  return JSON.stringify({
    type: question.type,
    code: normalizeQuestionCode(question),
    correctAnswer,
    reviewCriteria: [...(question.reviewCriteria || [])].sort(),
    referenceCases,
  })
}

export function validateQuestionBank(bank) {
  const errors = []
  if (!validator(bank)) {
    errors.push(...validator.errors.map((error) => `${error.instancePath || '/'} ${error.message}`))
    return errors
  }

  if (new Set(bank.topics.map((topic) => topic.id)).size !== bank.topics.length) errors.push('Topic ids must be unique.')
  const topicIds = new Set(bank.topics.map((topic) => topic.id))
  const ids = new Set()
  const prompts = new Set()
  const contentFingerprints = new Set()
  const families = new Map()
  const types = new Map()
  const coverage = new Map()

  for (const question of bank.questions) {
    if (ids.has(question.id)) errors.push(`${question.id}: duplicate question id.`)
    ids.add(question.id)
    if (!topicIds.has(question.topicId)) errors.push(`${question.id}: topic is missing from the topic catalog.`)

    const promptKey = normalize(question.prompt)
    if (prompts.has(promptKey)) errors.push(`${question.id}: duplicate prompt across the bank.`)
    prompts.add(promptKey)
    const contentFingerprint = questionContentFingerprint(question)
    if (contentFingerprints.has(contentFingerprint)) errors.push(`${question.id}: duplicate practice content.`)
    contentFingerprints.add(contentFingerprint)
    const familyKey = `${question.topicId}|${question.variantFamily}|${question.difficulty}`
    families.set(familyKey, (families.get(familyKey) || 0) + 1)
    types.set(question.type, (types.get(question.type) || 0) + 1)
    coverage.set(`${question.topicId}|${question.difficulty}`, (coverage.get(`${question.topicId}|${question.difficulty}`) || 0) + 1)

    if (question.type === 'fill-blank' && !question.code.includes('___')) {
      errors.push(`${question.id}: fill-blank question needs a visible blank marker in code.`)
    }

    if (question.type === 'write-method') {
      const names = new Set(question.referenceCases.map((example) => normalize(example.name)))
      if (names.size !== question.referenceCases.length) errors.push(`${question.id}: reference case names must be unique.`)
      if (question.referenceCases.length < 2) errors.push(`${question.id}: add standard and edge reference cases.`)
      if (question.referenceCases.some((example) => example.name.trim().length < 2 || !example.input.trim() || !example.expected.trim())) {
        errors.push(`${question.id}: reference cases need a name with at least two characters and nonblank input and expected result.`)
      }
      continue
    }

    const optionIds = new Set(question.options.map((option) => option.id))
    if (optionIds.size !== question.options.length) errors.push(`${question.id}: choice ids are duplicated.`)
    const choiceText = question.options.map((option) => normalizeChoice(option.text))
    if (new Set(choiceText).size !== choiceText.length) errors.push(`${question.id}: choices contain duplicate wording and may be ambiguous.`)
    if (!optionIds.has(question.correctOptionId)) errors.push(`${question.id}: correctOptionId does not identify exactly one listed choice.`)
    const correctAnswer = question.options.find((option) => option.id === question.correctOptionId)?.text
    if (correctAnswer && question.hints.some((hint) => repeatsAnswerWords(hint, correctAnswer))) {
      errors.push(`${question.id}: a hint repeats the correct choice.`)
    }
  }

  for (const topic of bank.topics) {
    for (const difficulty of ['easy', 'medium', 'hard']) {
      if (!coverage.has(`${topic.id}|${difficulty}`)) errors.push(`${topic.id}: no ${difficulty} question is available.`)
    }
  }
  for (const type of ['predict-output', 'fill-blank', 'fix-bug', 'write-method']) {
    if (!types.has(type)) errors.push(`The bank is missing ${type} questions.`)
  }
  for (const [family, count] of families) {
    if (count < 2) errors.push(`${family}: add a sibling question at the same difficulty for a focused retry.`)
  }
  return errors
}
