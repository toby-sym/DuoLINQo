import Ajv2020 from 'ajv/dist/2020.js'
import schema from './question-template.schema.json' with { type: 'json' }

const validator = new Ajv2020({ allErrors: true, strict: true, strictRequired: false }).compile(schema)

function fill(template, values) {
  const rendered = template.replace(/\{\{([a-zA-Z0-9_]+)\}\}/g, (match, key) => {
    if (!(key in values)) throw new Error(`Missing template value ${key}.`)
    return String(values[key])
  })
  if (/\{\{[^}]+\}\}/.test(rendered)) throw new Error('An unresolved placeholder remains in a materialized question.')
  return rendered
}

export function materializeQuestionTemplates(batch) {
  if (!validator(batch)) {
    const problems = validator.errors.map((error) => `${error.instancePath || '/'} ${error.message}`).join('; ')
    throw new Error(`Question template validation failed: ${problems}`)
  }

  return batch.templates.flatMap((template) => template.variants.map((variant) => {
    if (template.operation !== 'strict-greater-than-then-scale') throw new Error(`Unsupported reference operation: ${template.operation}`)
    const expected = variant.values.filter((value) => value > variant.minimum)
      .map((value) => value * variant.factor).join(', ') || '(empty)'
    if (expected !== variant.expectedOutput) {
      throw new Error(`${template.id}-${variant.idSuffix}: expected output does not match the reference operation (${expected}).`)
    }

    const values = {
      ...variant,
      values: variant.values.join(', '),
      idSuffix: variant.idSuffix,
    }
    const options = template.options.map((option) => ({ id: option.id, text: fill(option.textTemplate, values) }))
    const correctChoices = options.filter((option) => option.id === template.correctOptionId && option.text === variant.expectedOutput)
    if (correctChoices.length !== 1) throw new Error(`${template.id}-${variant.idSuffix}: the reference output must match exactly one correct option.`)

    return {
      id: `${template.id}-${variant.idSuffix}`,
      topicId: template.topicId,
      difficulty: template.difficulty,
      type: template.type,
      variantFamily: template.variantFamily,
      sourceTemplate: template.id,
      tags: [...template.tags],
      title: fill(template.titleTemplate, values),
      prompt: fill(template.promptTemplate, values),
      code: fill(template.codeTemplate, values),
      options,
      correctOptionId: template.correctOptionId,
      hints: template.hints.map((hint) => fill(hint, values)),
      explanation: fill(template.explanationTemplate, values),
      referenceSolution: fill(template.referenceSolutionTemplate, values),
    }
  }))
}
