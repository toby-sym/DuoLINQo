import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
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
  it('shows progress as practice tried instead of correctness points', async () => {
    const fetchMock = vi.fn((path) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ cardsAttempted: 7, reviewedCodeCards: 2, completedSessions: 3 }))
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: null }))
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    try {
      render(<App />)
      expect(await screen.findByRole('heading', { name: 'Hi ada, ready?' })).toBeTruthy()
      const tried = screen.getByText('Questions tried').closest('.stat-description')
      expect(tried.previousElementSibling.textContent).toBe('7')
      expect(tried.textContent).toContain('Each card counts once, whatever the answer')
      expect(screen.getByText(/Progress records practice, not a score/)).toBeTruthy()
      expect(screen.queryByText('Questions solved')).toBeNull()
    } finally {
      vi.unstubAllGlobals()
    }
  })

  it('opens recent attempts with their answer, hints, explanation, and safe code review label', async () => {
    const recentAttempts = [
      {
        id: 'recent-miss', questionTitle: 'Keep matching values', topicName: 'LINQ', difficulty: 'easy',
        questionType: 'fill-blank', outcome: 'incorrect', correct: false, reviewed: false,
        yourAnswer: 'Select', explanation: 'Where keeps values that pass the condition.',
        referenceSolution: 'values.Where(value => value.IsReady)', hintsUsed: 1,
      },
      {
        id: 'recent-code', questionTitle: 'Write a safe total', topicName: 'Methods & collections', difficulty: 'medium',
        questionType: 'write-method', outcome: 'open-response', correct: null, reviewed: true,
        yourAnswer: 'static int Sum() => 0;', explanation: 'Filter first, then add the matching values.',
        referenceSolution: 'values.Where(IsReady).Sum()', hintsUsed: 2,
      },
    ]
    const freshQuestion = {
      id: 'fresh-variation', topicId: 'linq', topicName: 'LINQ', difficulty: 'easy', type: 'fill-blank',
      title: 'Keep ready values', prompt: 'Complete the query.', code: 'values.____(value => value.IsReady)',
      options: [{ id: 'where', text: 'Where' }, { id: 'select', text: 'Select' }],
      hintsAvailable: 1, hintsUsed: 0, hintsRevealed: [], hasResponse: false, feedback: null,
    }
    const freshSession = practiceSession(freshQuestion)
    freshSession.total = 1
    const fetchMock = vi.fn((path) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ cardsAttempted: 1, reviewedCodeCards: 1, completedSessions: 0, recentAttempts }))
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: null }))
      if (path === '/api/practice-attempts/recent-miss/retry') return Promise.resolve(response({ available: true, session: freshSession }))
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    try {
      render(<App />)
      expect(await screen.findByRole('heading', { name: 'Come back to what you tried.' })).toBeTruthy()
      const missTitle = screen.getByText('Keep matching values')
      const missDetails = missTitle.closest('details')
      expect(missDetails.open).toBe(false)
      expect(missDetails.textContent).toContain('Review answer')
      expect(missDetails.textContent).toContain('1 hint used')
      const user = userEvent.setup()
      await user.click(missDetails.querySelector('summary'))
      expect(await within(missDetails).findByText('Where keeps values that pass the condition.')).toBeTruthy()
      expect(within(missDetails).getByText('Select')).toBeTruthy()
      expect(within(missDetails).getByText('values.Where(value => value.IsReady)')).toBeTruthy()

      const codeTitle = screen.getByText('Write a safe total')
      const codeDetails = codeTitle.closest('details')
      expect(codeDetails.textContent).toContain('Approach reviewed')
      await user.click(codeDetails.querySelector('summary'))
      expect(await within(codeDetails).findByText('This response was not run or automatically graded.')).toBeTruthy()
      expect(within(codeDetails).getByText('static int Sum() => 0;')).toBeTruthy()

      await user.click(within(missDetails).getByRole('button', { name: /Try a fresh variation/ }))
      expect(await screen.findByRole('heading', { name: 'Keep ready values' })).toBeTruthy()
      expect(document.querySelector('.session-counter').textContent).toContain('QUESTION')
      expect(document.querySelector('.session-counter').textContent).not.toContain('QUESTIONS')
      expect(fetchMock.mock.calls.some(([path, options]) => path === '/api/practice-attempts/recent-miss/retry' && options?.method === 'POST')).toBe(true)
    } finally {
      vi.unstubAllGlobals()
    }
  })

  it('moves to the next card when refreshing progress fails after advancing', async () => {
    const answeredQuestion = {
      id: 'already-answered-card',
      topicId: 'linq',
      topicName: 'LINQ',
      difficulty: 'easy',
      type: 'fill-blank',
      title: 'The answered card',
      prompt: 'Choose the filtering operator.',
      code: 'values.____(value => value.IsReady)',
      options: [{ id: 'where', text: 'Where' }, { id: 'select', text: 'Select' }],
      hintsAvailable: 0,
      hintsUsed: 0,
      hintsRevealed: [],
      hasResponse: true,
      feedback: {
        correct: true,
        openResponse: false,
        reviewed: true,
        canRetry: false,
        submittedOptionId: 'where',
        explanation: 'Where keeps values that match.',
        referenceSolution: 'values.Where(value => value.IsReady)',
      },
    }
    const nextQuestion = {
      ...answeredQuestion,
      id: 'next-card-after-advance',
      title: 'The next card',
      hasResponse: false,
      feedback: null,
    }
    const active = { ...practiceSession(answeredQuestion), id: 'progress-failure-session', position: 1 }
    const next = { ...active, position: 2, currentQuestion: nextQuestion }
    let progressReads = 0
    const fetchMock = vi.fn((path) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') {
        progressReads += 1
        if (progressReads === 1) return Promise.resolve(response({ cardsAttempted: 1, reviewedCodeCards: 0, completedSessions: 0 }))
        return Promise.reject(new Error('Progress refresh failed.'))
      }
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: active }))
      if (path === '/api/sessions/progress-failure-session/advance') return Promise.resolve(response({}))
      if (path === '/api/sessions/progress-failure-session') return Promise.resolve(response(next))
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    try {
      render(<App />)
      expect(await screen.findByRole('heading', { name: answeredQuestion.title })).toBeTruthy()
      const user = userEvent.setup()
      await user.click(screen.getByRole('button', { name: /Next question/ }))

      expect(await screen.findByRole('heading', { name: nextQuestion.title })).toBeTruthy()
      const progress = screen.getByRole('progressbar', { name: 'Round progress' })
      expect(progress.getAttribute('aria-valuetext')).toBe('33% complete; question 2 of 3')
      await waitFor(() => expect(screen.getByRole('alert').textContent).toContain('Progress refresh failed.'))
      expect(fetchMock.mock.calls.filter(([path]) => path === '/api/sessions/progress-failure-session/advance')).toHaveLength(1)
    } finally {
      vi.unstubAllGlobals()
    }
  })

  it('shows a paused round and resumes the saved question without starting a new set', async () => {
    const question = {
      id: 'paused-card',
      topicId: 'linq',
      topicName: 'LINQ',
      difficulty: 'medium',
      type: 'predict-output',
      title: 'Continue reading the query result',
      prompt: 'What value does the query return?',
      code: 'var value = values.First();',
      options: [{ id: 'one', text: 'One' }, { id: 'two', text: 'Two' }, { id: 'three', text: 'Three' }],
      hintsAvailable: 1,
      hintsUsed: 0,
      hintsRevealed: [],
      hasResponse: false,
      feedback: null,
    }
    const active = { ...practiceSession(question), id: 'paused-session', position: 2, total: 4 }
    const recentAttempts = [{
      id: 'paused-practice', questionTitle: 'Earlier question', topicName: 'LINQ', difficulty: 'easy',
      questionType: 'predict-output', outcome: 'incorrect', correct: false, reviewed: false,
      yourAnswer: 'No values', explanation: 'Keep the matching values.', referenceSolution: 'values.Where(IsReady)', hintsUsed: 0,
    }]
    const fetchMock = vi.fn((path) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ cardsAttempted: 1, reviewedCodeCards: 0, completedSessions: 0, recentAttempts }))
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: active }))
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    try {
      render(<App />)
      expect(await screen.findByRole('heading', { name: question.title })).toBeTruthy()
      const user = userEvent.setup()
      await user.click(screen.getByRole('button', { name: /Pause this round/ }))

      expect(await screen.findByRole('heading', { name: 'Hi ada, ready?' })).toBeTruthy()
      expect(screen.getByText('YOUR ROUND IS PAUSED')).toBeTruthy()
      expect(screen.getByText('QUESTION 2 OF 4')).toBeTruthy()
      const savedQuestion = screen.getByText(question.title)
      expect(savedQuestion.parentElement.textContent).toContain('Continue with')
      expect(savedQuestion.parentElement.textContent).toContain('in LINQ')
      expect(screen.queryByRole('button', { name: /Quick play/ })).toBeNull()
      expect(screen.queryByRole('button', { name: /Make my own/ })).toBeNull()
      const earlierDetails = screen.getByText('Earlier question').closest('details')
      await user.click(earlierDetails.querySelector('summary'))
      expect(within(earlierDetails).getByText('Finish your paused round before starting another variation.')).toBeTruthy()
      expect(within(earlierDetails).queryByRole('button', { name: /Try a fresh variation/ })).toBeNull()

      await user.click(screen.getByRole('button', { name: /Continue this round/ }))
      expect(await screen.findByRole('heading', { name: question.title })).toBeTruthy()
      expect(fetchMock.mock.calls.some(([path, options]) => path === '/api/sessions' && options?.method === 'POST')).toBe(false)
    } finally {
      vi.unstubAllGlobals()
    }
  })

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
      if (path === '/api/progress') return Promise.resolve(response({ cardsAttempted: 0, reviewedCodeCards: 0, completedSessions: 0 }))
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
      if (path === '/api/progress') return Promise.resolve(response({ cardsAttempted: 0, reviewedCodeCards: 0, completedSessions: 0 }))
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
      const firstChoice = screen.getByRole('radio', { name: /Where/ })
      const selectedChoice = screen.getByRole('radio', { name: /Select/ })
      firstChoice.focus()
      await user.keyboard('{ArrowDown}')
      expect(selectedChoice.getAttribute('aria-checked')).toBe('true')

      await user.click(await screen.findByRole('button', { name: /Get a hint/ }))
      expect((await screen.findByRole('status')).textContent).toContain(hint)
      await waitFor(() => expect(document.activeElement).toBe(selectedChoice))
      expect(selectedChoice.getAttribute('aria-checked')).toBe('true')
      expect(screen.queryByRole('button', { name: /Get a hint|Another hint/ })).toBeNull()

      await user.click(screen.getByRole('button', { name: /Check this answer/ }))
      const feedback = await screen.findByRole('region', { name: 'Answer feedback' })
      expect(feedback.textContent).toContain('Where keeps values that pass a condition.')
      expect(feedback.textContent).toContain('Your answer: Select')
      expect(feedback.textContent).toContain('values.Where(value => value.IsReady)')
      expect(feedback.textContent).toContain('Your attempt still counts as practice.')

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

  it('saves a pending method draft before pausing the round', async () => {
    const question = {
      id: 'pause-draft-card',
      topicId: 'methods',
      topicName: 'Methods & collections',
      difficulty: 'medium',
      type: 'write-method',
      title: 'Pause after writing a method',
      prompt: 'Write the method body.',
      code: 'static int Count()',
      options: [],
      hintsAvailable: 0,
      hintsUsed: 0,
      hintsRevealed: [],
      draft: null,
      hasResponse: false,
      feedback: null,
    }
    const active = { ...practiceSession(question), id: 'pause-draft-session', topicIds: ['methods'] }
    const events = []
    let finishDraftSave
    const fetchMock = vi.fn((path, options = {}) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') {
        events.push('progress')
        return Promise.resolve(response({ cardsAttempted: 0, reviewedCodeCards: 0, completedSessions: 0 }))
      }
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: active }))
      if (path === '/api/sessions/pause-draft-session/draft') {
        events.push('draft')
        expect(options.body).toBe(JSON.stringify({ code: 'first draft' }))
        return new Promise((resolve) => { finishDraftSave = resolve })
      }
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    try {
      render(<App />)
      const editor = await screen.findByLabelText('Your C# method attempt')
      fireEvent.change(editor, { target: { value: 'first draft' } })
      const user = userEvent.setup()
      await user.click(screen.getByRole('button', { name: /Pause this round/ }))

      await waitFor(() => expect(events).toEqual(['progress', 'draft']))
      expect(screen.queryByText('YOUR ROUND IS PAUSED')).toBeNull()
      expect(editor.disabled).toBe(true)

      await act(async () => finishDraftSave(response(null, 204)))
      expect(await screen.findByRole('heading', { name: 'Hi ada, ready?' })).toBeTruthy()
      expect(events).toEqual(['progress', 'draft', 'progress'])
    } finally {
      vi.unstubAllGlobals()
    }
  })

  it('keeps the editor open when saving a draft before pausing fails', async () => {
    const question = {
      id: 'pause-failure-card',
      topicId: 'methods',
      topicName: 'Methods & collections',
      difficulty: 'medium',
      type: 'write-method',
      title: 'Keep the unsaved method visible',
      prompt: 'Write the method body.',
      code: 'static int Count()',
      options: [],
      hintsAvailable: 0,
      hintsUsed: 0,
      hintsRevealed: [],
      draft: null,
      hasResponse: false,
      feedback: null,
    }
    const active = { ...practiceSession(question), id: 'pause-failure-session', topicIds: ['methods'] }
    const fetchMock = vi.fn((path) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ cardsAttempted: 0, reviewedCodeCards: 0, completedSessions: 0 }))
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: active }))
      if (path === '/api/sessions/pause-failure-session/draft') return Promise.reject(new Error('Draft save failed.'))
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    try {
      render(<App />)
      const editor = await screen.findByLabelText('Your C# method attempt')
      fireEvent.change(editor, { target: { value: 'keep this draft' } })
      const user = userEvent.setup()
      await user.click(screen.getByRole('button', { name: /Pause this round/ }))

      const alert = await screen.findByRole('alert')
      expect(alert.textContent).toContain('Draft save failed.')
      expect(screen.getByRole('heading', { name: question.title })).toBeTruthy()
      expect(screen.queryByText('YOUR ROUND IS PAUSED')).toBeNull()
      expect(screen.getByLabelText('Your C# method attempt').value).toBe('keep this draft')
      expect(fetchMock.mock.calls.filter(([path]) => path === '/api/progress')).toHaveLength(1)
    } finally {
      vi.unstubAllGlobals()
    }
  })

  it('flushes a pending method draft when the document becomes hidden', async () => {
    const question = {
      id: 'draft-card',
      topicId: 'methods',
      topicName: 'Methods & collections',
      difficulty: 'medium',
      type: 'write-method',
      title: 'Draft a small method',
      prompt: 'Write the method body.',
      code: 'static int Sum()',
      options: [],
      hintsAvailable: 0,
      hintsUsed: 0,
      hintsRevealed: [],
      draft: null,
      hasResponse: false,
      feedback: null,
    }
    const active = { ...practiceSession(question), id: 'draft-session', topicIds: ['methods'] }
    const fetchMock = vi.fn((path, options = {}) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ cardsAttempted: 0, reviewedCodeCards: 0, completedSessions: 0 }))
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: active }))
      if (path === '/api/sessions/draft-session/draft') return Promise.resolve(response({}))
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)
    const originalVisibility = Object.getOwnPropertyDescriptor(document, 'visibilityState')

    try {
      render(<App />)
      const editor = await screen.findByRole('textbox', { name: 'Your C# method attempt' })
      fireEvent.change(editor, { target: { value: 'unsaved pass' } })
      Object.defineProperty(document, 'visibilityState', { configurable: true, value: 'hidden' })
      fireEvent(document, new Event('visibilitychange'))

      await waitFor(() => {
        const draftCalls = fetchMock.mock.calls.filter(([path]) => path === '/api/sessions/draft-session/draft')
        expect(draftCalls).toHaveLength(1)
        expect(JSON.parse(draftCalls[0][1].body).code).toBe('unsaved pass')
      })
    } finally {
      if (originalVisibility) Object.defineProperty(document, 'visibilityState', originalVisibility)
      else delete document.visibilityState
      vi.unstubAllGlobals()
    }
  })

  it('drains queued drafts before saving an open-code attempt', async () => {
    const submittedCode = 'static int CountPositive(IReadOnlyList<int> values) => values.Count(value => value > 0);'
    const question = {
      id: 'code-race-question',
      topicId: 'methods',
      topicName: 'Methods & collections',
      difficulty: 'easy',
      type: 'write-method',
      title: 'Count positive values',
      prompt: 'Write CountPositive.',
      code: 'static int CountPositive(IReadOnlyList<int> values)',
      options: [],
      hintsAvailable: 0,
      hintsUsed: 0,
      hintsRevealed: [],
      draft: null,
      hasResponse: false,
      feedback: null,
    }
    const initialSession = { ...practiceSession(question), id: 'draft-code-race-session', topicIds: ['methods'], total: 1 }
    const feedback = {
      correct: null,
      openResponse: true,
      reviewed: false,
      canRetry: false,
      explanation: 'Count each value that meets the condition.',
      referenceSolution: submittedCode,
      reviewCriteria: ['Checks every value.', 'Returns zero when no values match.'],
      submittedCode,
    }
    const submittedSession = {
      ...initialSession,
      currentQuestion: { ...question, hasResponse: true, feedback },
    }
    const events = []
    let finishFirstDraft
    let finishFinalDraft
    let draftRequests = 0
    const fetchMock = vi.fn((path, options = {}) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ cardsAttempted: 0, reviewedCodeCards: 0, completedSessions: 0 }))
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: initialSession }))
      if (path === '/api/sessions/draft-code-race-session/draft') {
        expect(JSON.parse(options.body).code).toBe(submittedCode)
        events.push('draft')
        draftRequests += 1
        if (draftRequests === 1) return new Promise((resolve) => { finishFirstDraft = resolve })
        if (draftRequests === 2) return new Promise((resolve) => { finishFinalDraft = resolve })
        throw new Error('Unexpected extra draft save.')
      }
      if (path === '/api/sessions/draft-code-race-session/code') {
        events.push('code')
        expect(JSON.parse(options.body).code).toBe(submittedCode)
        return Promise.resolve(response({ openResponse: true, codingExecutionEnabled: false, session: submittedSession }))
      }
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    try {
      render(<App />)
      const editor = await screen.findByRole('textbox', { name: 'Your C# method attempt' })
      fireEvent.change(editor, { target: { value: submittedCode } })
      await waitFor(() => expect(draftRequests).toBe(1), { timeout: 2000 })

      const user = userEvent.setup()
      await user.click(screen.getByRole('button', { name: /Save my attempt & compare/ }))
      expect(events).toEqual(['draft'])
      expect(screen.queryByRole('region', { name: 'Answer feedback' })).toBeNull()

      await act(async () => finishFirstDraft(response({})))
      await waitFor(() => expect(draftRequests).toBe(2))
      expect(events).toEqual(['draft', 'draft'])
      expect(screen.queryByRole('region', { name: 'Answer feedback' })).toBeNull()

      await act(async () => finishFinalDraft(response({})))
      expect(await screen.findByRole('region', { name: 'Answer feedback' })).toBeTruthy()
      expect(events).toEqual(['draft', 'draft', 'code'])
      expect(screen.queryByRole('alert')).toBeNull()
    } finally {
      vi.unstubAllGlobals()
    }
  })

  it('keeps open-code attempts ungraded until the learner reviews the reference', async () => {
    const submittedCode = 'static int SumAbove(IEnumerable<int> values, int minimum) => values.Where(value => value > minimum).Sum();'
    const question = {
      id: 'open-method',
      topicId: 'methods',
      topicName: 'Methods & collections',
      difficulty: 'easy',
      type: 'write-method',
      title: 'Sum the qualifying values',
      prompt: 'Write a method that returns values strictly above a minimum.',
      code: 'static int SumAbove(IEnumerable<int> values, int minimum)',
      options: [],
      hintsAvailable: 1,
      hintsUsed: 0,
      hintsRevealed: [],
      draft: null,
      hasResponse: false,
      feedback: null,
    }
    const initialSession = { ...practiceSession(question), id: 'open-code-session', topicIds: ['methods'], total: 1 }
    const feedback = {
      correct: null,
      openResponse: true,
      reviewed: false,
      canRetry: false,
      explanation: 'Filter with a strict comparison, then sum the matching values.',
      referenceSolution: submittedCode,
      reviewCriteria: ['Uses a strict greater-than comparison.', 'Returns zero when no values match.'],
      submittedCode,
    }
    const submittedSession = {
      ...initialSession,
      currentQuestion: { ...question, hasResponse: true, feedback },
    }
    const reviewedSession = {
      ...submittedSession,
      currentQuestion: { ...submittedSession.currentQuestion, feedback: { ...feedback, reviewed: true } },
    }
    const completedSession = { ...reviewedSession, completed: true }
    let progressReads = 0
    const fetchMock = vi.fn((path, options = {}) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') {
        progressReads += 1
        return Promise.resolve(response({ cardsAttempted: 0, reviewedCodeCards: progressReads > 1 ? 1 : 0, completedSessions: progressReads > 1 ? 1 : 0 }))
      }
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: initialSession }))
      if (path === '/api/sessions/open-code-session/hint') return Promise.resolve(response({ hint: 'Think about one small step in the method before you type it.' }))
      if (path === '/api/sessions/open-code-session/code') {
        expect(JSON.parse(options.body).code).toBe(submittedCode)
        return Promise.resolve(response({ openResponse: true, codingExecutionEnabled: false, session: submittedSession }))
      }
      if (path === '/api/sessions/open-code-session/review') return Promise.resolve(response({ reviewed: true, session: reviewedSession }))
      if (path === '/api/sessions/open-code-session/advance') return Promise.resolve(response({}))
      if (path === '/api/sessions/open-code-session') return Promise.resolve(response(completedSession))
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    try {
      render(<App />)
      const user = userEvent.setup()
      expect(await screen.findByText(/The pool is small: 1 curated card is available/)).toBeTruthy()
      const editor = await screen.findByRole('textbox', { name: 'Your C# method attempt' })
      expect(editor.disabled).toBe(false)
      await user.click(screen.getByRole('button', { name: /Get a hint/ }))
      expect(await screen.findByText('Think about one small step in the method before you type it.')).toBeTruthy()
      await waitFor(() => expect(document.activeElement).toBe(editor))
      fireEvent.change(editor, { target: { value: submittedCode } })
      await user.click(screen.getByRole('button', { name: /Save my attempt & compare/ }))

      const feedbackCard = await screen.findByRole('region', { name: 'Answer feedback' })
      expect(feedbackCard.textContent).toContain('This response is for practice, not a score.')
      expect(feedbackCard.textContent).toContain('Filter with a strict comparison')
      expect(feedbackCard.textContent).toContain('Uses a strict greater-than comparison.')
      expect(feedbackCard.textContent).toContain(submittedCode)
      expect(screen.getByRole('textbox', { name: 'Your C# method attempt' }).disabled).toBe(true)
      expect(progressReads).toBe(1)
      expect(fetchMock.mock.calls.some(([path]) => /\/(run|execute)$/.test(path))).toBe(false)

      await user.click(screen.getByRole('button', { name: /I reviewed the approach/ }))
      expect(await screen.findByRole('button', { name: /Finish this round/ })).toBeTruthy()
      expect(progressReads).toBe(1)
      await user.click(screen.getByRole('button', { name: /Finish this round/ }))

      expect(await screen.findByRole('heading', { name: /One more thing/ })).toBeTruthy()
      expect(screen.getByText('code approaches reviewed').previousElementSibling.textContent).toBe('1')
      expect(screen.getByText('questions tried').previousElementSibling.textContent).toBe('0')
      expect(progressReads).toBe(2)
    } finally {
      vi.unstubAllGlobals()
    }
  })
})
