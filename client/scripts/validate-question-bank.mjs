import { readFile } from 'node:fs/promises'
import { fileURLToPath } from 'node:url'
import { dirname, resolve } from 'node:path'
import { validateQuestionBank } from '../src/question-bank-validation.js'

const here = dirname(fileURLToPath(import.meta.url))
const bankPath = resolve(here, '../../src/DuoLINQo.Api/QuestionBank/question-bank.v1.json')
const bank = JSON.parse(await readFile(bankPath, 'utf8'))
const errors = validateQuestionBank(bank)

if (errors.length) {
  console.error(`Question bank validation failed (${errors.length} issue${errors.length === 1 ? '' : 's'}):`)
  for (const error of errors) console.error(`- ${error}`)
  process.exitCode = 1
} else {
  const types = Object.entries(Object.groupBy(bank.questions, (question) => question.type))
    .map(([type, questions]) => `${type}: ${questions.length}`)
    .join(', ')
  console.log(`Question bank ${bank.bankVersion}: ${bank.questions.length} questions across ${bank.topics.length} topics (${types}).`)
}
