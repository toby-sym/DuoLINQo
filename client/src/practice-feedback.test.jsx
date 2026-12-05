import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import App from './App.jsx'

const response = (data) => ({ ok: true, status: 200, json: async () => data })

function practiceSession(question) {
  return {
    id: 'learning-session',
    difficulty: 'easy',
    topicIds: ['linq'],
    position: 1,
    total: 3,
    completed: false,
    currentQuestion: question,
  }
}

describe('the practice feedback loop', () => {
  it('announces the completion percentage and current question after a saved round resumes', async () => {
    const question = {
      id: 'restored-question',
      topicId: 'linq',
      topicName: 'LINQ',
      difficulty: 'easy',
      type: 'predict-output',
      title: 'Keep the matching values',
      prompt: 'What values remain?',
      code: 'values.Where(value => value > 0)',
      options: [{ id: 'positive', text: 'Positive values' }, { id: 'all', text: 'All values' }],
      hintsAvailable: 1,
      hintsUsed: 0,
      hintsRevealed: [],
      hasResponse: false,
      feedback: null,
    }
    const resumed = { ...practiceSession(question), position: 2 }
    const fetchMock = vi.fn((path) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ solvedCards: 0, reviewedCodeCards: 0, completedSessions: 0 }))
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: resumed }))
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    try {
      render(<App />)
      const progress = await screen.findByRole('progressbar', { name: 'Round progress' })
      expect(progress.getAttribute('aria-valuenow')).toBe('33')
      expect(progress.getAttribute('aria-valuetext')).toBe('33% complete; question 2 of 3')
    } finally {
      vi.unstubAllGlobals()
    }
  })

  it('offers a hint before answering, explains a miss, then opens a fresh variation', async () => {
    const firstQuestion = {
      id: 'filter-values',
      topicId: 'linq',
      topicName: 'LINQ',
      difficulty: 'easy',
      type: 'fill-blank',
      title: 'Keep the matching values',
      prompt: 'Which operator keeps only the values that pass a condition?',
      code: 'var ready = values.____(value => value.IsReady);',
      options: [
        { id: 'where', text: 'Where' },
        { id: 'select', text: 'Select' },
        { id: 'count', text: 'Count' },
      ],
      hintsAvailable: 1,
      hintsUsed: 0,
      hintsRevealed: [],
      hasResponse: false,
      feedback: null,
    }
    const missedQuestion = {
      ...firstQuestion,
      hasResponse: true,
      feedback: {
        correct: false,
        openResponse: false,
        reviewed: true,
        canRetry: true,
        submittedOptionId: 'select',
        explanation: 'Where keeps values that pass a condition. Select changes each value.',
        referenceSolution: 'values.Where(value => value.IsReady)',
      },
    }
    const freshQuestion = {
      ...firstQuestion,
      id: 'filter-prices',
      title: 'Keep only the affordable prices',
      prompt: 'Choose the operator that keeps prices below the limit.',
      code: 'var affordable = prices.____(price => price < limit);',
    }
    const fetchMock = vi.fn((path, options = {}) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ solvedCards: 0, reviewedCodeCards: 0, completedSessions: 0 }))
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: practiceSession(firstQuestion) }))
      if (path === '/api/sessions/learning-session/hint') {
        return Promise.resolve(response({ hint: 'Think about whether each value is kept or changed.', remaining: 0 }))
      }
      if (path === '/api/sessions/learning-session/answer') {
        expect(JSON.parse(options.body).optionId).toBe('select')
        return Promise.resolve(response({ session: practiceSession(missedQuestion) }))
      }
      if (path === '/api/sessions/learning-session/retry') {
        return Promise.resolve(response({
          available: true,
          message: 'Try the same idea with a fresh set of values.',
          session: practiceSession(freshQuestion),
        }))
      }
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    try {
      render(<App />)
      const progress = await screen.findByRole('progressbar', { name: 'Round progress' })
      expect(progress.getAttribute('aria-valuemin')).toBe('0')
      expect(progress.getAttribute('aria-valuemax')).toBe('100')
      expect(progress.getAttribute('aria-valuenow')).toBe('0')
      expect(progress.getAttribute('aria-valuetext')).toBe('0% complete; question 1 of 3')
      const user = userEvent.setup()
      const hint = 'Think about whether each value is kept or changed.'
      await user.click(await screen.findByRole('button', { name: /Get a hint/ }))
      expect((await screen.findByRole('status')).textContent).toContain(hint)

      await user.click(screen.getByRole('radio', { name: /Select/ }))
      await user.click(screen.getByRole('button', { name: /Check this answer/ }))
      const feedback = await screen.findByRole('region', { name: 'Answer feedback' })
      expect(feedback.textContent).toContain('Where keeps values that pass a condition.')
      expect(feedback.textContent).toContain('values.Where(value => value.IsReady)')
      expect(feedback.textContent).toContain('progress is not reduced')

      await user.click(screen.getByRole('button', { name: /Try a fresh variation/ }))
      const retryMessage = await screen.findByText('Try the same idea with a fresh set of values.')
      expect(within(retryMessage.closest('[role="status"]')).getByRole('button', { name: 'Dismiss message' })).toBeTruthy()
      const nextHeading = await screen.findByRole('heading', { name: 'Keep only the affordable prices' })
      expect(screen.queryByRole('region', { name: 'Answer feedback' })).toBeNull()
      expect(screen.queryByText(hint)).toBeNull()
      expect(fetchMock.mock.calls.some(([path]) => path === '/api/sessions/learning-session/retry')).toBe(true)
      await waitFor(() => expect(document.activeElement).toBe(nextHeading))
    } finally {
      vi.unstubAllGlobals()
    }
  })
})
