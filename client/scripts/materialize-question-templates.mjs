import { readFile, writeFile } from 'node:fs/promises'
import { resolve } from 'node:path'
import { materializeQuestionTemplates } from '../src/question-template-generator.js'
import { validateQuestionBank } from '../src/question-bank-validation.js'

const templatePath = resolve(process.cwd(), 'authoring/question-templates.v1.json')
const bankPath = resolve(process.cwd(), '../src/DuoLINQo.Api/QuestionBank/question-bank.v1.json')
const batch = JSON.parse(await readFile(templatePath, 'utf8'))
const bank = JSON.parse(await readFile(bankPath, 'utf8'))
const generated = materializeQuestionTemplates(batch)
const templateIds = new Set(batch.templates.map((template) => template.id))
const retained = bank.questions.filter((question) => !templateIds.has(question.sourceTemplate))
const nextIds = new Set(retained.map((question) => question.id))
for (const question of generated) {
  if (nextIds.has(question.id)) throw new Error(`Generated id ${question.id} already belongs to a hand-authored question.`)
  nextIds.add(question.id)
}

const nextBank = { ...bank, questions: [...retained, ...generated] }
const bankErrors = validateQuestionBank(nextBank)
if (bankErrors.length) throw new Error(`Materialized bank failed validation: ${bankErrors.join('; ')}`)

if (process.argv.includes('--write')) {
  await writeFile(bankPath, `${JSON.stringify(nextBank, null, 2)}\n`)
  console.log(`Wrote ${generated.length} variants to ${bankPath}. Run npm run validate:bank next.`)
} else {
  console.log(`Previewed ${generated.length} validated variants. Pass --write to update the bank.`)
}
