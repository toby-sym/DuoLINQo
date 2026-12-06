import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { validateQuestionBank } from './question-bank-validation.js'
import { materializeQuestionTemplates } from './question-template-generator.js'

const bankPath = resolve(process.cwd(), '../src/DuoLINQo.Api/QuestionBank/question-bank.v1.json')
const bank = JSON.parse(readFileSync(bankPath, 'utf8'))

describe('tagged question bank', () => {
  it('matches its schema and minimum pool sizes for every topic and level', () => {
    expect(validateQuestionBank(bank)).toEqual([])
    expect(bank.bankVersion).toBe('1.14.71')
    expect(bank.questions).toHaveLength(172)
    for (const topic of bank.topics) {
      for (const difficulty of ['easy', 'medium', 'hard']) {
        expect(bank.questions.filter((question) => question.topicId === topic.id && question.difficulty === difficulty).length).toBeGreaterThanOrEqual(5)
      }
    }
  })

  it('covers IDisposable cleanup at scope exit and all control-flow paths', () => {
    const prediction = bank.questions.find((item) => item.id === 'interfaces-medium-predict-using-disposal')
    const repair = bank.questions.find((item) => item.id === 'interfaces-medium-fix-using-all-exits')

    expect(prediction.variantFamily).toBe('interface-disposable-lifetime')
    expect(repair.variantFamily).toBe(prediction.variantFamily)
    expect(prediction.options.find((option) => option.id === prediction.correctOptionId).text)
      .toBe('False, False, True')
    expect(repair.options.find((option) => option.id === repair.correctOptionId).text)
      .toBe('using (resource) { if (!hasValue) return false; work(); return true; }')
    expect(repair.referenceCases.map(({ expected }) => expected)).toEqual([
      'returns false; resource disposed',
      'returns true; resource disposed',
      'exception escapes; resource disposed',
    ])
    expect(repair.hints.join(' ')).not.toMatch(/using|Dispose/i)
  })

  it('distinguishes writable and read-only collection contracts', () => {
    const prediction = bank.questions.find((item) => item.id === 'interfaces-medium-predict-mutable-collection-add')
    const repair = bank.questions.find((item) => item.id === 'interfaces-medium-fix-mutable-collection-contract')

    expect(prediction.difficulty).toBe('medium')
    expect(prediction.variantFamily).toBe('interface-mutable-collection-contract')
    expect(repair.variantFamily).toBe(prediction.variantFamily)
    expect(repair.type).toBe('fix-bug')
    expect(prediction.options.find((option) => option.id === prediction.correctOptionId).text).toBe('2')
    expect(repair.options.find((option) => option.id === repair.correctOptionId).text).toBe('ICollection<string>')
    expect(prediction.referenceCases.map(({ expected }) => expected)).toEqual(['2', '1', '3'])
    expect(repair.referenceCases.map(({ expected }) => expected)).toEqual(['["new", "featured"]', '["featured"]'])
    expect(repair.hints.join(' ')).not.toContain('ICollection')
    expect(repair.hints.join(' ')).not.toContain('.Add(')
  })

  it('covers safe integer parsing across malformed and boundary inputs', () => {
    const prediction = bank.questions.find((item) => item.id === 'foundations-easy-predict-safe-integer-parse')
    const repair = bank.questions.find((item) => item.id === 'foundations-easy-fix-safe-integer-parse')

    expect(prediction.type).toBe('predict-output')
    expect(prediction.variantFamily).toBe('foundations-safe-integer-parsing')
    expect(repair.variantFamily).toBe(prediction.variantFamily)
    expect(repair.type).toBe('fix-bug')
    expect(prediction.options.find((option) => option.id === prediction.correctOptionId).text)
      .toBe('18, invalid, invalid, -2147483648')
    expect(prediction.referenceCases.map(({ input, expected }) => [input, expected])).toEqual([
      ['18', '18'],
      ['later', 'invalid'],
      ['2147483648', 'invalid'],
      ['-2147483648', '-2147483648'],
    ])
    expect(repair.options.find((option) => option.id === repair.correctOptionId).text)
      .toBe('int.TryParse(input, out var value) ? value : 0')
    expect(repair.referenceCases.map(({ input, expected }) => [input, expected])).toEqual([
      ['25', '25'],
      ['-3', '-3'],
      ['2147483647', '2147483647'],
      ['later', '0'],
      ['2147483648', '0'],
    ])
    expect(prediction.hints.join(' ')).not.toMatch(/TryParse/i)
    expect(repair.hints.join(' ')).not.toMatch(/TryParse/i)
  })

  it('covers the distinct maximum method family with duplicate and edge references', () => {
    const method = bank.questions.find((item) => item.id === 'methods-hard-write-second-distinct-maximum')
    const repair = bank.questions.find((item) => item.id === 'methods-hard-fix-distinct-maximum-tie')

    expect(method.variantFamily).toBe('second-distinct-maximum')
    expect(repair.variantFamily).toBe(method.variantFamily)
    expect(method.referenceCases.map((testCase) => testCase.expected)).toEqual(['8', '-7', '-2147483648', 'null', 'null'])
    expect(repair.options.find((option) => option.id === repair.correctOptionId).text)
      .toBe('value < largest.Value && (second is null || value > second.Value)')
  })

  it('covers SelectMany filtering, item order, and empty inner groups', () => {
    const fill = bank.questions.find((item) => item.id === 'linq-medium-fill-flatten-ready-batches')
    const prediction = bank.questions.find((item) => item.id === 'linq-medium-predict-flatten-filtered-values')

    expect(fill.type).toBe('fill-blank')
    expect(fill.difficulty).toBe('medium')
    expect(fill.variantFamily).toBe('linq-select-many-flatten')
    expect(fill.options.find((option) => option.id === fill.correctOptionId).text).toBe('SelectMany')
    expect(fill.referenceSolution).toContain('.SelectMany(')
    expect(fill.hints.join(' ')).not.toMatch(/SelectMany/i)

    expect(prediction.type).toBe('predict-output')
    expect(prediction.variantFamily).toBe(fill.variantFamily)
    expect(prediction.options.find((option) => option.id === prediction.correctOptionId).text).toBe('3, 7')
    expect(prediction.referenceSolution).toContain('3, then 7')
  })

  it('distinguishes null fallback from assignment and preserves empty strings', () => {
    const question = bank.questions.find((item) => item.id === 'foundations-medium-fill-null-coalescing-fallback')

    expect(question.type).toBe('fill-blank')
    expect(question.difficulty).toBe('medium')
    expect(question.variantFamily).toBe('foundations-null-coalescing')
    expect(question.options.find((option) => option.id === question.correctOptionId).text).toBe('??')
    expect(question.referenceSolution).toContain('nickname ?? "Guest"')
    expect(question.hints.join(' ')).not.toContain('??')
  })

  it('offers a repair variant for string interpolation', () => {
    const prediction = bank.questions.find((item) => item.id === 'foundations-easy-predict-interpolation')
    const fix = bank.questions.find((item) => item.id === 'foundations-easy-fix-interpolation-marker')

    expect(fix.type).toBe('fix-bug')
    expect(fix.variantFamily).toBe(prediction.variantFamily)
    expect(fix.options.find((option) => option.id === fix.correctOptionId).text).toBe('Add $ before the opening quote.')
    expect(fix.referenceSolution).toContain('Console.WriteLine($"')
    expect(fix.hints.join(' ')).not.toMatch(/\$|@|interpolat/i)
  })

  it('teaches C# remainders and verifies signed parity references', () => {
    const remainder = bank.questions.find((item) => item.id === 'foundations-easy-fill-remainder')
    const parity = bank.questions.find((item) => item.id === 'foundations-easy-fix-negative-parity')

    expect(remainder.type).toBe('fill-blank')
    expect(remainder.variantFamily).toBe('foundations-integer-remainder')
    expect(remainder.code).toContain('17 ___ 5')
    expect(remainder.options.find((option) => option.id === remainder.correctOptionId).text).toBe('%')
    expect(remainder.referenceSolution).toContain('17 = 3 * 5 + 2')

    expect(parity.type).toBe('fix-bug')
    expect(parity.variantFamily).toBe(remainder.variantFamily)
    expect(parity.options.find((option) => option.id === parity.correctOptionId).text).toBe('value % 2 == 0')
    expect(parity.referenceSolution).toContain('-5 % 2 as -1')
    expect(parity.hints.join(' ')).not.toContain('value % 2 == 0')
  })

  it('covers key-based LINQ Distinct for records with different titles', () => {
    const prediction = bank.questions.find((item) => item.id === 'linq-medium-predict-distinct-by-code')
    const repair = bank.questions.find((item) => item.id === 'linq-medium-fix-distinct-by-key')

    expect(prediction.variantFamily).toBe('linq-distinct-values')
    expect(repair.variantFamily).toBe(prediction.variantFamily)
    expect(prediction.options.find((option) => option.id === prediction.correctOptionId).text).toBe('2')
    expect(repair.options.find((option) => option.id === repair.correctOptionId).text).toBe('books.DistinctBy(book => book.Code)')
    expect(repair.referenceSolution).toContain('DistinctBy(book => book.Code)')
    expect(repair.hints.join(' ')).not.toMatch(/DistinctBy/i)
  })

  it('covers LINQ grouping and counts the members of each group', () => {
    const prediction = bank.questions.find((item) => item.id === 'linq-medium-predict-group-count')
    const repair = bank.questions.find((item) => item.id === 'linq-medium-fix-group-count-source')

    expect(prediction.variantFamily).toBe('linq-grouped-aggregates')
    expect(repair.variantFamily).toBe(prediction.variantFamily)
    expect(prediction.options.find((option) => option.id === prediction.correctOptionId).text).toBe('3')
    expect(repair.options.find((option) => option.id === repair.correctOptionId).text).toBe('Count = group.Count()')
    expect(repair.referenceSolution).toContain('group.Count()')
    expect(repair.hints.join(' ')).not.toMatch(/group\.Count\s*\(/i)
  })

  it('covers beginner LINQ Sum for negative and empty inputs', () => {
    const prediction = bank.questions.find((item) => item.id === 'linq-easy-predict-sum-mixed-values')
    const repair = bank.questions.find((item) => item.id === 'linq-easy-fix-sum-count')

    expect(prediction.variantFamily).toBe('linq-sum-values')
    expect(repair.variantFamily).toBe(prediction.variantFamily)
    expect(prediction.options.find((option) => option.id === prediction.correctOptionId).text).toBe('7')
    expect(repair.options.find((option) => option.id === repair.correctOptionId).text).toBe('return values.Sum();')
    expect(repair.referenceSolution).toContain('Sum()')
    expect(repair.hints.join(' ')).not.toMatch(/\.Sum\s*\(/i)
  })

  it('covers LINQ Distinct for repeated string values', () => {
    const prediction = bank.questions.find((item) => item.id === 'linq-easy-predict-distinct-count')
    const repair = bank.questions.find((item) => item.id === 'linq-easy-fix-distinct-count')

    expect(prediction.variantFamily).toBe('linq-distinct-values')
    expect(repair.variantFamily).toBe(prediction.variantFamily)
    expect(prediction.options.find((option) => option.id === prediction.correctOptionId).text).toBe('3')
    expect(repair.options.find((option) => option.id === repair.correctOptionId).text).toBe('codes.Distinct().Count()')
    expect(repair.referenceSolution).toContain('Distinct().Count()')
    expect(repair.hints.join(' ')).not.toMatch(/Distinct/i)
  })

  it('covers empty-sequence Any behavior and correcting a sequence to a boolean', () => {
    const empty = bank.questions.find((item) => item.id === 'linq-easy-fill-any-empty-sequence')
    const fix = bank.questions.find((item) => item.id === 'linq-easy-fix-any-boolean')

    expect(empty.type).toBe('fill-blank')
    expect(empty.variantFamily).toBe('linq-any-predicate')
    expect(empty.code).toContain('Array.Empty<int>().___')
    expect(empty.options.find((option) => option.id === empty.correctOptionId).text).toBe('Any')
    expect(empty.referenceSolution).toContain('false')
    expect(empty.referenceSolution).toContain('empty source')
    expect(empty.hints.join(' ')).not.toMatch(/\bAny\b/i)

    expect(fix.type).toBe('fix-bug')
    expect(fix.variantFamily).toBe(empty.variantFamily)
    expect(fix.code).toContain('.Where(')
    expect(fix.options.find((option) => option.id === fix.correctOptionId).text).toBe('Replace Where with Any.')
    expect(fix.referenceSolution).toContain('.Any(')
    expect(fix.hints.join(' ')).not.toMatch(/\bAny\b/i)
  })

  it('covers empty-sequence All behavior and the non-empty guard', () => {
    const prediction = bank.questions.find((item) => item.id === 'linq-easy-predict-all-empty-sequence')
    const repair = bank.questions.find((item) => item.id === 'linq-easy-fix-all-requires-values')

    expect(prediction.type).toBe('predict-output')
    expect(prediction.variantFamily).toBe('linq-all-nonempty-validation')
    expect(prediction.options.find((option) => option.id === prediction.correctOptionId).text).toBe('True')
    expect(prediction.referenceSolution).toContain('empty sequence')

    expect(repair.type).toBe('fix-bug')
    expect(repair.variantFamily).toBe(prediction.variantFamily)
    expect(repair.options.find((option) => option.id === repair.correctOptionId).text)
      .toBe('return values.Count > 0 && values.All(value => value > 0);')
    expect(repair.hints.join(' ')).not.toMatch(/\.All\(|&&|\bCount\b/i)
  })

  it('covers Join multiplicity and counts unique matched IDs after projection', () => {
    const prediction = bank.questions.find((item) => item.id === 'linq-hard-predict-join-duplicate-keys')
    const repair = bank.questions.find((item) => item.id === 'linq-hard-fix-join-unique-matches')

    expect(prediction.difficulty).toBe('hard')
    expect(prediction.variantFamily).toBe('linq-join-duplicate-keys')
    expect(prediction.options.find((option) => option.id === prediction.correctOptionId).text).toBe('4 rows')
    expect(prediction.referenceSolution).toContain('2 submitted values with ID 7')

    expect(repair.type).toBe('fix-bug')
    expect(repair.variantFamily).toBe(prediction.variantFamily)
    expect(repair.options.find((option) => option.id === repair.correctOptionId).text).toBe('Apply Distinct() to the projected join result before counting.')
    expect(repair.referenceSolution).toContain('.Distinct().Count()')
    expect(repair.hints.join(' ')).not.toMatch(/distinct/i)
  })

  it('distinguishes read-only list and collection interface contracts', () => {
    const indexed = bank.questions.find((item) => item.id === 'interfaces-medium-fill-readonly-list')
    const counted = bank.questions.find((item) => item.id === 'interfaces-medium-predict-readonly-count')

    expect(indexed.type).toBe('fill-blank')
    expect(indexed.variantFamily).toBe('readonly-collection-contract')
    expect(indexed.code).toContain('___<string>')
    expect(indexed.options.find((option) => option.id === indexed.correctOptionId).text).toBe('IReadOnlyList')
    expect(indexed.hints.join(' ')).not.toMatch(/\bIReadOnlyList\b/i)

    expect(counted.type).toBe('predict-output')
    expect(counted.variantFamily).toBe(indexed.variantFamily)
    expect(counted.options.find((option) => option.id === counted.correctOptionId).text).toBe('3')
    expect(counted.hints.join(' ')).not.toMatch(/\b3\b/)
  })

  it('teaches HashSet insertion results and keeps first-seen values', () => {
    const duplicate = bank.questions.find((item) => item.id === 'methods-medium-predict-hashset-duplicate')
    const firstSeen = bank.questions.find((item) => item.id === 'methods-medium-fill-hashset-first-name')

    expect(duplicate.variantFamily).toBe('methods-hashset-unique-values')
    expect(duplicate.options.find((option) => option.id === duplicate.correctOptionId).text).toBe('False: 1')
    expect(firstSeen.type).toBe('fill-blank')
    expect(firstSeen.variantFamily).toBe(duplicate.variantFamily)
    expect(firstSeen.code).toContain('uniqueNames.___(name)')
    expect(firstSeen.options.find((option) => option.id === firstSeen.correctOptionId).text).toBe('Add')
    expect(firstSeen.hints.join(' ')).not.toMatch(/\bAdd\b/i)
  })

  it('gives HashSet practice a first-seen method-writing variant', () => {
    const fill = bank.questions.find((item) => item.id === 'methods-medium-fill-hashset-first-name')
    const method = bank.questions.find((item) => item.id === 'methods-medium-write-first-seen-names')

    expect(method.type).toBe('write-method')
    expect(method.variantFamily).toBe(fill.variantFamily)
    expect(method.referenceSolution).toContain('if (seen.Add(name)) result.Add(name)')
    expect(method.referenceCases.map((testCase) => testCase.expected)).toEqual(['[Ada, Mira, Lin]', '[]', '[Mira]', '[Lin, Ada, Mira]'])
    expect(method.reviewCriteria).toHaveLength(4)
  })

  it('states the non-empty input assumption for loop-based maximum questions', () => {
    const question = bank.questions.find((item) => item.id === 'methods-medium-fix-early-return')
    expect(question.prompt).toContain('Assume values is non-empty.')
  })

  it('rejects duplicate ids and option wording that can make a choice ambiguous', () => {
    const duplicate = structuredClone(bank)
    duplicate.questions[1].id = duplicate.questions[0].id
    duplicate.questions[1].options[1].text = duplicate.questions[1].options[0].text
    const errors = validateQuestionBank(duplicate)
    expect(errors.some((error) => error.includes('duplicate question id'))).toBe(true)
    expect(errors.some((error) => error.includes('duplicate wording'))).toBe(true)
  })

  it('rejects choices that differ only by whitespace', () => {
    const duplicate = structuredClone(bank)
    const question = duplicate.questions.find((item) => item.options)
    question.options[0].text = 'Keep matching values'
    question.options[1].text = '  Keep   matching values  '

    expect(validateQuestionBank(duplicate).some((error) => error.includes('duplicate wording'))).toBe(true)
  })

  it('preserves meaningful spaces inside string outputs', () => {
    const distinct = structuredClone(bank)
    const question = distinct.questions.find((item) => item.options)
    question.options[0].text = 'two words'
    question.options[1].text = 'twowords'

    expect(validateQuestionBank(distinct).some((error) => error.includes('duplicate wording'))).toBe(false)
  })

  it('preserves case-sensitive C# output choices as distinct answers', () => {
    const question = bank.questions.find((item) => item.id === 'interfaces-medium-fill-output')
    expect(question.options[0].text.toLocaleLowerCase('en')).toBe(question.options[1].text.toLocaleLowerCase('en'))
    expect(validateQuestionBank(bank)).toEqual([])
  })

  it('shows the interface dispatch item as a real fill-in-the-blank', () => {
    const question = bank.questions.find((item) => item.id === 'interfaces-medium-fill-output')
    expect(question.type).toBe('fill-blank')
    expect(question.prompt).toContain('belongs in the blank')
    expect(question.code).toContain('formatter.____("practice")')
    expect(question.options.map((option) => option.text)).toEqual(['Format', 'format', 'ToUpperInvariant'])
    expect(question.options.find((option) => option.id === question.correctOptionId).text).toBe('Format')
  })

  it('teaches how a class declares multiple interface contracts', () => {
    const fill = bank.questions.find((item) => item.id === 'interfaces-easy-fill-multiple-contracts')
    const fix = bank.questions.find((item) => item.id === 'interfaces-easy-fix-multiple-contracts')
    expect(fill.type).toBe('fill-blank')
    expect(fill.variantFamily).toBe('interfaces-multiple-contracts')
    expect(fill.code).toContain('Player : ___')
    expect(fill.options.find((option) => option.id === fill.correctOptionId).text).toBe('IName, IScore')
    expect(fix.type).toBe('fix-bug')
    expect(fix.variantFamily).toBe(fill.variantFamily)
    expect(fix.options.find((option) => option.id === fix.correctOptionId).text).toContain(', IScore')
  })

  it('offers TryAdd method-writing variants with representative and duplicate-key cases', () => {
    const scoreMethod = bank.questions.find((item) => item.id === 'methods-medium-write-try-add-score')
    const priceMethod = bank.questions.find((item) => item.id === 'methods-medium-write-try-add-price')

    expect(scoreMethod.type).toBe('write-method')
    expect(scoreMethod.variantFamily).toBe('methods-dictionary-try-add')
    expect(scoreMethod.referenceCases).toHaveLength(3)
    expect(priceMethod.type).toBe('write-method')
    expect(priceMethod.variantFamily).toBe(scoreMethod.variantFamily)
    expect(priceMethod.referenceCases[2].expected).toContain('=0')
  })

  it('pairs dictionary presence with a value check in hard methods', () => {
    const price = bank.questions.find((item) => item.id === 'methods-hard-fill-positive-price')
    const threshold = bank.questions.find((item) => item.id === 'methods-hard-fix-score-threshold')

    expect(price.type).toBe('fill-blank')
    expect(price.variantFamily).toBe('dictionary-guarded-value')
    expect(price.code).toContain('TryGetValue(sku, out var price) ___ price > 0m')
    expect(price.options.find((option) => option.id === price.correctOptionId).text).toBe('&&')
    expect(price.hints.every((hint) => !/&&/.test(hint))).toBe(true)
    expect(threshold.type).toBe('fix-bug')
    expect(threshold.variantFamily).toBe(price.variantFamily)
    expect(threshold.options.find((option) => option.id === threshold.correctOptionId).text).toContain('&&')
  })

  it('covers first-maximum index behavior and tie handling in hard methods', () => {
    const write = bank.questions.find((item) => item.id === 'methods-hard-write-first-maximum-index')
    const fix = bank.questions.find((item) => item.id === 'methods-hard-fix-maximum-tie')

    expect(write.type).toBe('write-method')
    expect(write.variantFamily).toBe('first-maximum-index')
    expect(write.referenceCases.map((item) => item.expected)).toEqual(['1', '1', '-1'])
    expect(write.referenceSolution).toContain('scores[i] > scores[bestIndex]')

    expect(fix.type).toBe('fix-bug')
    expect(fix.variantFamily).toBe(write.variantFamily)
    expect(fix.code).toContain('scores[i] >= scores[bestIndex]')
    expect(fix.options.find((option) => option.id === fix.correctOptionId).text).toBe('Replace >= with >.')
    expect(fix.hints.join(' ')).not.toMatch(/>=|>/)
  })

  it('distinguishes a secondary LINQ sort from a new primary sort', () => {
    const prediction = bank.questions.find((item) => item.id === 'linq-hard-predict-secondary-order')
    const correction = bank.questions.find((item) => item.id === 'linq-hard-fix-primary-sort')

    expect(prediction.type).toBe('predict-output')
    expect(prediction.variantFamily).toBe('linq-secondary-ordering')
    expect(prediction.options.find((option) => option.id === prediction.correctOptionId).text).toBe('Alpha:2, Alpha:1, Beta:3')
    expect(prediction.referenceSolution).toContain('Alpha:2, Alpha:1, Beta:3')

    expect(correction.type).toBe('fix-bug')
    expect(correction.variantFamily).toBe(prediction.variantFamily)
    expect(correction.options.find((option) => option.id === correction.correctOptionId).text).toBe('ThenByDescending(entry => entry.Score)')
    expect(correction.hints.join(' ')).not.toMatch(/\bThenByDescending\b/i)
  })

  it('keeps the out-parameter hint focused on the failed-search meaning', () => {
    const question = bank.questions.find((item) => item.id === 'methods-hard-fix-out-parameter-default')

    expect(question.hints[0]).toContain('out parameter')
    expect(question.hints[1]).toMatch(/failed search|not found/i)
    expect(question.hints.join(' ')).not.toMatch(/sentinel|index\s*=\s*-1/i)
  })

  it('covers grouped counting and summing with hard LINQ blanks', () => {
    const counts = bank.questions.find((item) => item.id === 'linq-hard-fill-group-count')
    const totals = bank.questions.find((item) => item.id === 'linq-hard-fill-group-points')

    expect(counts.type).toBe('fill-blank')
    expect(counts.variantFamily).toBe('linq-grouped-aggregates')
    expect(counts.code).toContain('group.___()')
    expect(counts.options.find((option) => option.id === counts.correctOptionId).text).toBe('Count')
    expect(counts.hints.every((hint) => !/\bCount\b/i.test(hint))).toBe(true)
    expect(totals.type).toBe('fill-blank')
    expect(totals.variantFamily).toBe(counts.variantFamily)
    expect(totals.code).toContain('group.___(submission => submission.Points)')
    expect(totals.options.find((option) => option.id === totals.correctOptionId).text).toBe('Sum')
    expect(totals.hints.every((hint) => !/\bSum\b/i.test(hint))).toBe(true)
  })

  it('offers interface-member methods with alternate implementations', () => {
    const readName = bank.questions.find((item) => item.id === 'interfaces-easy-write-read-name')
    const formatName = bank.questions.find((item) => item.id === 'interfaces-easy-write-format-name')

    expect(readName.type).toBe('write-method')
    expect(readName.variantFamily).toBe('interface-member-method')
    expect(readName.referenceSolution).toContain('person.Name')
    expect(readName.referenceCases).toHaveLength(3)
    expect(formatName.type).toBe('write-method')
    expect(formatName.variantFamily).toBe(readName.variantFamily)
    expect(formatName.referenceSolution).toContain('formatter.Format(name)')
    expect(formatName.referenceCases).toHaveLength(3)
  })

  it('offers medium SelectMany methods with ordering and empty-sequence cases', () => {
    const tags = bank.questions.find((item) => item.id === 'linq-medium-write-flatten-tags')
    const scores = bank.questions.find((item) => item.id === 'linq-medium-write-flatten-scores')

    expect(tags.type).toBe('write-method')
    expect(tags.variantFamily).toBe('linq-select-many-flatten')
    expect(tags.referenceSolution).toContain('SelectMany')
    expect(tags.referenceCases).toHaveLength(3)
    expect(scores.type).toBe('write-method')
    expect(scores.variantFamily).toBe(tags.variantFamily)
    expect(scores.referenceSolution).toContain('SelectMany')
    expect(scores.referenceCases).toHaveLength(3)
  })

  it('covers LIFO stack operations and removes the newest value', () => {
    const prediction = bank.questions.find((item) => item.id === 'methods-easy-predict-stack-lifo')
    const repair = bank.questions.find((item) => item.id === 'methods-easy-fix-stack-pop')

    expect(prediction.variantFamily).toBe('stack-lifo')
    expect(repair.variantFamily).toBe(prediction.variantFamily)
    expect(prediction.options.find((option) => option.id === prediction.correctOptionId).text).toBe('Review, List, 2')
    expect(repair.options.find((option) => option.id === repair.correctOptionId).text).toBe('Use tasks.Pop().')
  })

  it('covers FIFO queue operations and removes the oldest value', () => {
    const prediction = bank.questions.find((item) => item.id === 'methods-easy-predict-queue-fifo')
    const repair = bank.questions.find((item) => item.id === 'methods-easy-fix-queue-dequeue')

    expect(prediction.variantFamily).toBe('queue-fifo')
    expect(repair.variantFamily).toBe(prediction.variantFamily)
    expect(prediction.options.find((option) => option.id === prediction.correctOptionId).text).toBe('Ada, Mira, 2')
    expect(repair.options.find((option) => option.id === repair.correctOptionId).text).toBe('tasks.Dequeue()')
  })

  it('covers RemoveAll counting duplicate predicate matches', () => {
    const prediction = bank.questions.find((item) => item.id === 'methods-medium-predict-remove-all-matches')
    const repair = bank.questions.find((item) => item.id === 'methods-medium-fix-remove-only-first-match')

    expect(prediction.variantFamily).toBe('list-remove-all-matches')
    expect(repair.variantFamily).toBe(prediction.variantFamily)
    expect(prediction.options.find((option) => option.id === prediction.correctOptionId).text).toBe('2: 7, 7, 9')
    expect(repair.options.find((option) => option.id === repair.correctOptionId).text).toContain('RemoveAll')
  })

  it('keeps a distinct medium lookup blank for stored-zero prices', () => {
    const easy = bank.questions.find((item) => item.id === 'methods-easy-fill-try-get-price')
    const medium = bank.questions.find((item) => item.id === 'methods-medium-fill-safe-lookup')

    expect(medium.type).toBe('fill-blank')
    expect(medium.difficulty).toBe('medium')
    expect(medium.variantFamily).toBe(easy.variantFamily)
    expect(medium.code).toContain('price == 0m')
    expect(medium.options.find((option) => option.id === medium.correctOptionId).text).toBe('TryGetValue')
  })

  it('checks that TryAdd preserves existing values and inserts missing keys', () => {
    const existing = bank.questions.find((item) => item.id === 'methods-medium-predict-try-add-existing')
    const overwrite = bank.questions.find((item) => item.id === 'methods-medium-fix-try-add-overwrite')
    expect(existing.variantFamily).toBe('methods-dictionary-try-add')
    expect(existing.options.find((option) => option.id === existing.correctOptionId).text).toBe('False: 7')
    expect(overwrite.variantFamily).toBe(existing.variantFamily)
    expect(overwrite.options.find((option) => option.id === overwrite.correctOptionId).text).toContain('TryAdd')
  })

  it('teaches null-coalescing as a fallback for nullable names', () => {
    const predict = bank.questions.find((item) => item.id === 'foundations-medium-predict-null-fallback')
    const fix = bank.questions.find((item) => item.id === 'foundations-medium-fix-null-fallback')
    expect(predict.type).toBe('predict-output')
    expect(predict.variantFamily).toBe('foundations-null-coalescing')
    expect(predict.options.find((option) => option.id === predict.correctOptionId).text).toBe('Guest')
    expect(fix.type).toBe('fix-bug')
    expect(fix.variantFamily).toBe(predict.variantFamily)
    expect(fix.options.find((option) => option.id === fix.correctOptionId).text).toContain('?? "Guest"')
  })

  it('teaches null-conditional member access with a paired retry card', () => {
    const fill = bank.questions.find((item) => item.id === 'foundations-medium-fill-null-conditional')
    const predict = bank.questions.find((item) => item.id === 'foundations-medium-predict-null-chain')

    expect(fill.type).toBe('fill-blank')
    expect(fill.variantFamily).toBe('foundations-null-conditional')
    expect(fill.code).toContain('profile___Label')
    expect(fill.options.find((option) => option.id === fill.correctOptionId).text).toBe('?.')
    expect(fill.hints.join(' ')).not.toMatch(/\?\./)

    expect(predict.type).toBe('predict-output')
    expect(predict.variantFamily).toBe(fill.variantFamily)
    expect(predict.options.find((option) => option.id === predict.correctOptionId).text).toBe('Guest')
    expect(predict.hints.join(' ')).not.toMatch(/\?\./)
  })

  it('gives maximum-loop learners a method-writing retry', () => {
    const fix = bank.questions.find((item) => item.id === 'methods-medium-fix-maximum-negative-values')
    const method = bank.questions.find((item) => item.id === 'methods-medium-write-maximum-or-null')

    expect(method.type).toBe('write-method')
    expect(method.variantFamily).toBe(fix.variantFamily)
    expect(method.referenceSolution).toContain('int? largest = null')
    expect(method.referenceCases.map((testCase) => testCase.expected)).toEqual(['11', '-3', 'null', '9', '8'])
    expect(method.reviewCriteria).toHaveLength(4)
  })

  it('gives safe list removal a reverse-index method-writing retry', () => {
    const repair = bank.questions.find((item) => item.id === 'foundations-medium-fix-remove-matching-values')
    const method = bank.questions.find((item) => item.id === 'foundations-medium-write-remove-negatives-backward')

    expect(method.type).toBe('write-method')
    expect(method.variantFamily).toBe(repair.variantFamily)
    expect(method.referenceSolution).toContain('values.Count - 1')
    expect(method.referenceCases.map((testCase) => testCase.expected)).toEqual(['[3,0,5]', '[4]', '[]', '[0,3,7]', '[]'])
    expect(method.reviewCriteria).toHaveLength(4)
  })

  it('pairs integer-average prediction with a fractional and overflow repair', () => {
    const prediction = bank.questions.find((item) => item.id === 'foundations-easy-predict-integer-average')
    const fix = bank.questions.find((item) => item.id === 'foundations-easy-fix-safe-average')

    expect(fix.type).toBe('fix-bug')
    expect(fix.variantFamily).toBe(prediction.variantFamily)
    expect(fix.options.find((option) => option.id === fix.correctOptionId).text).toBe('static double Average(int[] values) => values.Sum(value => (double)value) / values.Length;')
    expect(fix.referenceSolution).toBe(fix.options.find((option) => option.id === fix.correctOptionId).text)
    expect(fix.hints.join(' ')).not.toContain('Sum(value => (double)value)')
  })

  it('offers method-writing practice for filtering then shaping a sequence', () => {
    const prediction = bank.questions.find((item) => item.id === 'linq-easy-predict-over-five')
    const method = bank.questions.find((item) => item.id === 'linq-easy-write-double-above')

    expect(method.type).toBe('write-method')
    expect(method.variantFamily).toBe(prediction.variantFamily)
    expect(method.referenceSolution).toContain('.Where(value => value > minimum).Select(value => value * 2)')
    expect(method.referenceCases.map((testCase) => testCase.expected)).toEqual(['[16,22]', '[]', '[18,12]', '[]'])
    expect(method.reviewCriteria).toHaveLength(4)
  })

  it('gives the filter-then-take family a method-writing retry', () => {
    const prediction = bank.questions.find((item) => item.id === 'linq-medium-predict-filter-then-take')
    const fill = bank.questions.find((item) => item.id === 'linq-medium-fill-take-after-filter')
    const method = bank.questions.find((item) => item.id === 'linq-medium-write-first-two-above')

    expect(method.type).toBe('write-method')
    expect(method.variantFamily).toBe(prediction.variantFamily)
    expect(method.variantFamily).toBe(fill.variantFamily)
    expect(method.referenceSolution).toContain('.Where(value => value > minimum).Take(2).Select(value => value + 1)')
    expect(method.referenceCases.map((testCase) => testCase.expected)).toEqual(['[9,7]', '[10,9]', '[7]', '[]', '[]'])
    expect(method.reviewCriteria).toHaveLength(5)
  })

  it('balances the LINQ warm-up with boundary practice and short filter methods', () => {
    const boundary = bank.questions.find((item) => item.id === 'linq-easy-predict-inclusive-threshold')
    const boundaryFix = bank.questions.find((item) => item.id === 'linq-easy-fix-inclusive-threshold')
    const positive = bank.questions.find((item) => item.id === 'linq-easy-write-positive-values')
    const longWords = bank.questions.find((item) => item.id === 'linq-easy-write-long-words')

    expect(boundary.variantFamily).toBe('linq-inclusive-threshold')
    expect(boundary.options.find((option) => option.id === boundary.correctOptionId).text).toBe('5, 7')
    expect(boundaryFix.variantFamily).toBe(boundary.variantFamily)
    expect(boundaryFix.options.find((option) => option.id === boundaryFix.correctOptionId).text).toContain('>=')
    expect(positive.type).toBe('write-method')
    expect(positive.referenceCases).toHaveLength(3)
    expect(longWords.variantFamily).toBe('linq-filter-method')
    expect(longWords.referenceCases).toHaveLength(3)
  })

  it('rejects a hint that repeats the correct option case-insensitively', () => {
    const answerLeak = JSON.parse(JSON.stringify(bank))
    const question = answerLeak.questions.find((item) => item.id === 'linq-easy-fill-count-predicate')
    question.hints[1] = 'Choose COUNT for this result.'
    expect(validateQuestionBank(answerLeak).some((error) => error.includes('a hint repeats the correct choice'))).toBe(true)
  })

  it('rejects hints that repeat symbolic correct operators', () => {
    const answerLeaks = structuredClone(bank)
    const memberAccess = answerLeaks.questions.find((item) => item.id === 'foundations-medium-fill-null-conditional')
    const conjunction = answerLeaks.questions.find((item) => item.id === 'methods-hard-fill-positive-price')
    memberAccess.hints[1] = 'Use ?. when the receiver may be null.'
    conjunction.hints[1] = 'Use && when both conditions must pass.'

    const errors = validateQuestionBank(answerLeaks)
    expect(errors).toContain(`${memberAccess.id}: a hint repeats the correct choice.`)
    expect(errors).toContain(`${conjunction.id}: a hint repeats the correct choice.`)
  })

  it('pairs the LINQ count concept with a strict-boundary bug fix', () => {
    const prediction = bank.questions.find((item) => item.id === 'linq-easy-predict-count-boundary')
    const fix = bank.questions.find((item) => item.id === 'linq-easy-fix-count-matches')

    expect(fix.type).toBe('fix-bug')
    expect(fix.variantFamily).toBe(prediction.variantFamily)
    expect(fix.title).not.toMatch(/\bCount\b/i)
    expect(fix.prompt).not.toMatch(/\bCount\b/i)
    expect(fix.options.find((option) => option.id === fix.correctOptionId).text).toBe('int readyTotal = values.Count(value => value > 5);')
    expect(fix.referenceSolution).toContain('values.Count(value => value > 5)')
    expect(fix.hints.join(' ')).not.toMatch(/\bCount\b/i)
  })

  it('keeps the LINQ predicate hint from repeating its answer word', () => {
    const question = bank.questions.find((item) => item.id === 'linq-easy-fill-count-predicate')
    expect(question.title).not.toMatch(/\bCount\b/i)
    expect(question.prompt).not.toMatch(/\bCount\b/i)
    expect(question.hints.every((hint) => !/\bCount\b/i.test(hint))).toBe(true)
  })

  it('keeps list-removal hints from naming the answer method', () => {
    const question = bank.questions.find((item) => item.id === 'foundations-medium-fix-remove-matching-values')
    expect(question.hints[1]).toContain('one operation')
    expect(question.hints.join(' ').toLowerCase()).not.toContain('removeall')
  })

  it('keeps materialization hints from naming the answer API', () => {
    const medium = bank.questions.find((item) => item.id === 'linq-medium-fix-materialized-where')
    const hard = bank.questions.find((item) => item.id === 'linq-hard-fix-materialized-snapshot')

    expect(medium.hints[1]).toContain('before Add(7)')
    expect(hard.hints[1]).toContain('separate collection')
    for (const question of [medium, hard]) {
      expect(question.hints.join(' ')).not.toMatch(/\b(?:ToArray|ToList)\b/i)
    }
  })

  it('keeps interface hints from spelling out answer tokens', () => {
    const property = bank.questions.find((item) => item.id === 'interfaces-easy-fill-interface-property')
    const reset = bank.questions.find((item) => item.id === 'interfaces-easy-fix-public-implementation')
    const explicit = bank.questions.find((item) => item.id === 'interfaces-hard-fix-default-method')

    expect(property.hints.join(' ')).not.toMatch(/\bLabel\b/i)
    expect(reset.hints.join(' ')).not.toMatch(/\bpublic\b/i)
    expect(explicit.hints.join(' ')).not.toMatch(/\bIWriter\b/i)
    expect(property.hints[0]).toContain('interface-typed variable')
    expect(reset.hints[1]).toContain('visible to callers')
    expect(explicit.hints[1]).toContain('compile-time type')
  })

  it('covers safe widening and narrowing through IEnumerable<T>', () => {
    const covariance = bank.questions.find((item) => item.id === 'interfaces-hard-predict-enumerable-covariance')
    const narrowing = bank.questions.find((item) => item.id === 'interfaces-hard-fix-enumerable-narrowing')

    expect(covariance.variantFamily).toBe('enumerable-covariance')
    expect(narrowing.variantFamily).toBe(covariance.variantFamily)
    expect(covariance.options.find((option) => option.id === covariance.correctOptionId).text)
      .toBe('The assignment compiles and prints Ada, Mira.')
    expect(narrowing.options.find((option) => option.id === narrowing.correctOptionId).text)
      .toBe('IEnumerable<string> names = values.OfType<string>();')
    expect(narrowing.referenceSolution).toContain('OfType<string>()')
  })

  it('covers inherited members on hard interface contracts', () => {
    const write = bank.questions.find((item) => item.id === 'interfaces-hard-write-derived-contract-members')
    const fix = bank.questions.find((item) => item.id === 'interfaces-hard-fix-inherited-contract-member')

    expect(write.type).toBe('write-method')
    expect(write.variantFamily).toBe('interface-inherited-contract')
    expect(write.referenceCases.map((item) => item.expected)).toEqual(['ready', '""'])
    expect(write.referenceSolution).toContain('public string Read() => message;')
    expect(write.referenceSolution).toContain('public void Reset() => message = ""')

    expect(fix.type).toBe('fix-bug')
    expect(fix.variantFamily).toBe(write.variantFamily)
    expect(fix.code).toContain('IResettableTextSource : ITextSource')
    expect(fix.options.find((option) => option.id === fix.correctOptionId).text).toBe('public string Read() => message;')
    expect(fix.hints.join(' ')).not.toMatch(/\b(?:public|string|Read|message)\b/i)
  })

  it('covers hard generic comparison constraints with a pair of styles', () => {
    const fill = bank.questions.find((item) => item.id === 'interfaces-hard-fill-generic-comparison')
    const fix = bank.questions.find((item) => item.id === 'interfaces-hard-fix-generic-comparison-constraint')
    expect(fill.variantFamily).toBe('generic-comparable-constraint')
    expect(fill.type).toBe('fill-blank')
    expect(fill.options.find((option) => option.id === fill.correctOptionId).text).toBe('second')
    expect(fill.hints.join(' ')).not.toMatch(/\bsecond\b/i)
    expect(fix.variantFamily).toBe(fill.variantFamily)
    expect(fix.type).toBe('fix-bug')
    expect(fix.options.find((option) => option.id === fix.correctOptionId).text).toContain('IComparable<T>')
    expect(fix.hints.join(' ')).not.toMatch(/\bIComparable\b/i)
  })

  it('covers hard integer-widening reference cases with two styles', () => {
    const fill = bank.questions.find((item) => item.id === 'foundations-hard-fill-widen-before-add')
    const fix = bank.questions.find((item) => item.id === 'foundations-hard-fix-widen-before-add')
    expect(fill.variantFamily).toBe('widen-before-addition')
    expect(fill.type).toBe('fill-blank')
    expect(fill.options.find((option) => option.id === fill.correctOptionId).text).toBe('long')
    expect(fill.hints.join(' ').toLowerCase()).not.toContain('long')
    expect(fix.variantFamily).toBe(fill.variantFamily)
    expect(fix.type).toBe('fix-bug')
    expect(fix.options.find((option) => option.id === fix.correctOptionId).text).toContain('Cast left to long')
    expect(fix.referenceSolution).toContain('(long)left + right')
    expect(fix.hints.join(' ').toLowerCase()).not.toContain('long')
  })

  it('teaches explicit overflow handling for hard foundations arithmetic', () => {
    const prediction = bank.questions.find((item) => item.id === 'foundations-hard-predict-checked-overflow')
    const fix = bank.questions.find((item) => item.id === 'foundations-hard-fix-checked-increment')

    expect(prediction.type).toBe('predict-output')
    expect(prediction.variantFamily).toBe('checked-integer-overflow')
    expect(prediction.options.find((option) => option.id === prediction.correctOptionId).text)
      .toBe('It throws OverflowException before a value is printed.')
    expect(fix.type).toBe('fix-bug')
    expect(fix.variantFamily).toBe(prediction.variantFamily)
    expect(fix.options.find((option) => option.id === fix.correctOptionId).text)
      .toBe('Use checked(value + 1).')
    expect(fix.referenceSolution).toContain('checked(value + 1)')
    expect(fix.hints.join(' ').toLowerCase()).not.toContain('checked')
  })

  it('keeps audited hints from revealing the correct choice before submission', () => {
    const questionIds = [
      'interfaces-medium-fill-output',
      'methods-hard-predict-refill',
      'foundations-easy-fill-index',
      'interfaces-hard-predict-explicit-contract',
      'interfaces-easy-fill-multiple-contracts',
      'interfaces-easy-fix-multiple-contracts',
      'methods-medium-predict-try-add-existing',
      'methods-medium-fix-try-add-overwrite',
      'linq-easy-fill-count-predicate',
      'foundations-medium-predict-null-fallback',
      'foundations-medium-fix-null-fallback',
    ]
    for (const id of questionIds) {
      const question = bank.questions.find((item) => item.id === id)
      const correctAnswer = question.options.find((option) => option.id === question.correctOptionId).text
      const answerWord = new RegExp(`\b${correctAnswer}\b`, 'i')
      expect(question.hints.every((hint) => !answerWord.test(hint))).toBe(true)
    }
    expect(bank.questions.find((item) => item.id === 'interfaces-medium-fill-output').hints[1]).toContain('case-sensitive')
  })

  it('rejects fill-in-the-blank questions without a visible code marker', () => {
    const missingBlank = structuredClone(bank)
    const question = missingBlank.questions.find((item) => item.type === 'fill-blank')
    question.code = question.code.replace(/_+/g, '')

    expect(validateQuestionBank(missingBlank).some((error) => error.includes('visible blank marker in code'))).toBe(true)
  })

  it('rejects duplicate prompts even when they are assigned to different topics', () => {
    const duplicate = structuredClone(bank)
    duplicate.questions[1].prompt = duplicate.questions[0].prompt.toUpperCase()
    duplicate.questions[1].topicId = 'methods'

    expect(validateQuestionBank(duplicate).some((error) => error.includes('duplicate prompt'))).toBe(true)
  })

  it('rejects duplicated code and answer content when prompt wording changes', () => {
    const duplicate = structuredClone(bank)
    const copiedQuestion = structuredClone(duplicate.questions[0])
    copiedQuestion.id = 'same-content-different-id'
    copiedQuestion.title = 'A differently titled repeat'
    copiedQuestion.prompt = `${copiedQuestion.prompt} Use the same snippet and choose again.`
    duplicate.questions.push(copiedQuestion)

    expect(validateQuestionBank(duplicate).some((error) => error.includes('duplicate practice content'))).toBe(true)
  })

  it('rejects duplicate fill content when blank marker width differs', () => {
    const duplicate = structuredClone(bank)
    const original = duplicate.questions.find((item) => item.id === 'methods-easy-fill-try-get-price')
    const copiedQuestion = structuredClone(original)
    copiedQuestion.id = 'methods-medium-duplicate-lookup-width'
    copiedQuestion.difficulty = 'medium'
    copiedQuestion.title = 'Repeated dictionary lookup'
    copiedQuestion.prompt = `${original.prompt} Use a differently worded prompt.`
    copiedQuestion.code = copiedQuestion.code.replace(/_{3,}/g, '_____')
    duplicate.questions.push(copiedQuestion)

    expect(validateQuestionBank(duplicate).some((error) => error.includes('duplicate practice content'))).toBe(true)
  })

  it('includes representative and edge reference cases for every open-code prompt', () => {
    const openCode = bank.questions.filter((question) => question.type === 'write-method')
    expect(openCode.every((question) => question.reviewCriteria.length >= 2 && question.referenceCases.length >= 2)).toBe(true)
    const familyCounts = Object.groupBy(bank.questions, (question) => `${question.topicId}|${question.variantFamily}|${question.difficulty}`)
    expect(openCode.every((question) => familyCounts[`${question.topicId}|${question.variantFamily}|${question.difficulty}`].length >= 2)).toBe(true)
  })

  it('rejects blank reference-case details and duplicate normalized names', () => {
    const blankDetail = structuredClone(bank)
    blankDetail.questions.find((question) => question.type === 'write-method').referenceCases[0].expected = '   '
    expect(validateQuestionBank(blankDetail)).not.toEqual([])

    const shortName = structuredClone(bank)
    shortName.questions.find((question) => question.type === 'write-method').referenceCases[0].name = ' A '
    expect(validateQuestionBank(shortName).some((error) => error.includes('at least two characters'))).toBe(true)

    const duplicateName = structuredClone(bank)
    const question = duplicateName.questions.find((item) => item.id === 'linq-hard-write-total-over-threshold')
    question.referenceCases[1].name = 'MIXED-VALUES'
    expect(validateQuestionBank(duplicateName).some((error) => error.includes('reference case names must be unique'))).toBe(true)
  })

  it('gives every concept family an unseen sibling for retries', () => {
    const counts = Object.groupBy(bank.questions, (question) => `${question.topicId}|${question.variantFamily}|${question.difficulty}`)
    expect(Object.values(counts).every((family) => family.length >= 2)).toBe(true)
    const singleton = structuredClone(bank)
    singleton.questions[0].variantFamily = 'unpaired-concept'
    expect(validateQuestionBank(singleton).some((error) => error.includes('unpaired-concept'))).toBe(true)

    const wrongLevel = structuredClone(bank)
    wrongLevel.questions.find((question) => question.id === 'linq-medium-predict-where-select-boundary').difficulty = 'hard'
    expect(validateQuestionBank(wrongLevel).some((error) => error.includes('same difficulty'))).toBe(true)
  })

  it('covers record value equality separately from object identity', () => {
    const prediction = bank.questions.find((item) => item.id === 'foundations-hard-predict-record-value-equality')
    const repair = bank.questions.find((item) => item.id === 'foundations-hard-fix-record-membership-equality')

    expect(prediction.variantFamily).toBe('record-value-equality')
    expect(repair.variantFamily).toBe(prediction.variantFamily)
    expect(prediction.options.find((option) => option.id === prediction.correctOptionId).text).toBe('True, then False.')
    expect(repair.referenceSolution).toContain('badges.Contains(candidate)')
  })

  it('materializes offline parameterized variants and checks their answer keys against reference behavior', async () => {
    const templates = JSON.parse(readFileSync(resolve(process.cwd(), 'authoring/question-templates.v1.json'), 'utf8'))
    const generated = materializeQuestionTemplates(templates)
    expect(generated).toHaveLength(6)
    expect(generated.map((question) => question.referenceSolution)).toEqual([
      'The result is 16, 22.',
      'The result is 14, 18.',
      'The result is 9, 24.',
      'The result is 36, 48.',
      'The result is 25, 50.',
      'The result is 26.',
    ])
    expect(generated.every((question) => question.sourceTemplate === 'linq-where-scale-v1')).toBe(true)
  })
})
