import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import App from './App.jsx'

const response = (data) => ({ ok: true, status: 200, json: async () => data })

describe('account restoration', () => {
  it('keeps the dashboard hidden until saved progress and an active session are loaded', async () => {
    let resolveCurrentSession
    const fetchMock = vi.fn((path) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ cardsAttempted: 1, reviewedCodeCards: 0, completedSessions: 0 }))
      if (path === '/api/sessions/current') return new Promise((resolve) => { resolveCurrentSession = resolve })
      if (path === '/api/sessions/saved-session/answer') return Promise.resolve(response({ session: {
        id: 'saved-session', difficulty: 'easy', topicIds: ['linq'], position: 1, total: 2, completed: false,
        currentQuestion: {
          id: 'saved-question', topicId: 'linq', topicName: 'LINQ', difficulty: 'easy',
          type: 'fill-blank', title: 'Restore this saved card', prompt: 'Choose a sequence operator.',
          code: 'var values = source.Where(...);',
          options: [{ id: 'a', text: 'Select' }, { id: 'b', text: 'Where' }, { id: 'c', text: 'OrderBy' }],
          hintsAvailable: 0, hintsUsed: 0, hintsRevealed: [], hasResponse: true,
          feedback: { submittedOptionId: 'b', correct: true, openResponse: false, reviewed: true, canRetry: false,
            explanation: 'Where keeps items that match the condition.', referenceSolution: 'Where' },
        },
      } }))
      if (path === '/api/sessions/saved-session/advance') return Promise.resolve(response({ completed: false }))
      if (path === '/api/sessions/saved-session') return Promise.resolve(response({
        id: 'saved-session', difficulty: 'easy', topicIds: ['linq'], position: 2, total: 2, completed: false,
        currentQuestion: {
          id: 'next-saved-question', topicId: 'linq', topicName: 'LINQ', difficulty: 'easy',
          type: 'fill-blank', title: 'Focus follows the next card', prompt: 'Choose the projection operator.',
          code: 'var labels = source.Select(...);',
          options: [{ id: 'a', text: 'Select' }, { id: 'b', text: 'Where' }, { id: 'c', text: 'Count' }],
          hintsAvailable: 0, hintsUsed: 0, hintsRevealed: [], hasResponse: false, feedback: null,
        },
      }))
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    try {
      render(<App />)
      expect(screen.getByText('Checking your saved round and progress…')).toBeTruthy()
      expect(screen.queryByText('Where should we start today?')).toBeNull()
      await waitFor(() => expect(typeof resolveCurrentSession).toBe('function'))

      await act(async () => {
        resolveCurrentSession(response({
          session: {
            id: 'saved-session',
            difficulty: 'easy',
            topicIds: ['linq'],
            position: 1,
            total: 2,
            completed: false,
            currentQuestion: {
              id: 'saved-question',
              topicId: 'linq',
              topicName: 'LINQ',
              difficulty: 'easy',
              type: 'fill-blank',
              title: 'Restore this saved card',
              prompt: 'Choose a sequence operator.',
              code: 'var values = source.Where(...);',
              options: [
                { id: 'a', text: 'Select' },
                { id: 'b', text: 'Where' },
                { id: 'c', text: 'OrderBy' },
              ],
              hintsAvailable: 2,
              hintsUsed: 1,
              hintsRevealed: ['Where keeps matching values for this question.'],
              hasResponse: false,
              feedback: null,
            },
          },
        }))
      })

      const restoredHeading = await screen.findByRole('heading', { name: 'Restore this saved card' })
      expect(screen.getByText(/The pool is small: 2 curated cards are available for these filters\./)).toBeTruthy()
      expect(screen.getByText('Where keeps matching values for this question.')).toBeTruthy()
      expect(screen.queryByText('Where should we start today?')).toBeNull()
      await waitFor(() => expect(document.activeElement).toBe(restoredHeading))

      const user = userEvent.setup()
      await user.click(screen.getByRole('radio', { name: /Where/ }))
      await user.click(screen.getByRole('button', { name: /Check this answer/ }))
      const feedback = await screen.findByRole('region', { name: 'Answer feedback' })
      await waitFor(() => expect(document.activeElement).toBe(feedback))

      await user.click(screen.getByRole('button', { name: /Next question/ }))
      const nextHeading = await screen.findByRole('heading', { name: 'Focus follows the next card' })
      await waitFor(() => expect(document.activeElement).toBe(nextHeading))
    } finally {
      vi.unstubAllGlobals()
    }
  })

  it('keeps the dashboard blocked and retries a failed saved-round restore', async () => {
    const restoreMessage = 'The saved round could not be loaded. Try again.'
    let sessionRequestCount = 0
    const fetchMock = vi.fn((path) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ cardsAttempted: 3, reviewedCodeCards: 0, completedSessions: 1 }))
      if (path === '/api/sessions/current') {
        sessionRequestCount += 1
        if (sessionRequestCount === 1) {
          return Promise.resolve({ ok: false, status: 503, json: async () => ({ detail: restoreMessage }) })
        }
        return Promise.resolve(response({ session: {
          id: 'retry-session', difficulty: 'easy', topicIds: ['linq'], position: 1, total: 2,
          completed: false,
          currentQuestion: {
            id: 'retry-question', topicId: 'linq', topicName: 'LINQ', difficulty: 'easy',
            type: 'fill-blank', title: 'Resume this saved card', prompt: 'Choose the projection operator.',
            code: 'var labels = names.Select(...);',
            options: [{ id: 'a', text: 'Select' }, { id: 'b', text: 'Where' }, { id: 'c', text: 'Count' }],
            hintsAvailable: 0, hintsUsed: 0, hintsRevealed: [], hasResponse: false, feedback: null,
          },
        } }))
      }
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    try {
      render(<App />)
      const restoreHeading = await screen.findByRole('heading', { name: /reconnect to your practice space/i })
      expect(screen.getByRole('alert').textContent).toContain(restoreMessage)
      expect(screen.queryByText('Where should we start today?')).toBeNull()
      expect(sessionRequestCount).toBe(1)
      await waitFor(() => expect(document.activeElement).toBe(restoreHeading))

      const user = userEvent.setup()
      await user.click(screen.getByRole('button', { name: /Retry saved progress/ }))
      const restoredQuestion = await screen.findByRole('heading', { name: 'Resume this saved card' })
      expect(sessionRequestCount).toBe(2)
      await waitFor(() => expect(document.activeElement).toBe(restoredQuestion))
    } finally {
      vi.unstubAllGlobals()
    }
  })

  it('shows account access only after an unauthenticated check completes', async () => {
    vi.stubGlobal('fetch', vi.fn(() => Promise.resolve(response({ authenticated: false }))))
    try {
      render(<App />)
      expect(screen.getByText('Checking your saved round and progress…')).toBeTruthy()
      const user = userEvent.setup()
      const createAccount = await screen.findByRole('button', { name: 'Create account' })
      const signIn = screen.getByRole('button', { name: 'Sign in' })
      expect(createAccount.getAttribute('aria-pressed')).toBe('true')
      expect(signIn.getAttribute('aria-pressed')).toBe('false')
      await user.click(signIn)
      expect(signIn.getAttribute('aria-pressed')).toBe('true')
      expect(screen.getByRole('heading', { name: 'Good to see you again.' })).toBeTruthy()
    } finally {
      vi.unstubAllGlobals()
    }
  })

  it('restores an unsent method draft and saves edits to the active round', async () => {
    const fetchMock = vi.fn((path) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ cardsAttempted: 0, reviewedCodeCards: 0, completedSessions: 0 }))
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: {
        id: 'draft-session', difficulty: 'hard', topicIds: ['interfaces'], position: 1, total: 2,
        completed: false,
        currentQuestion: {
          id: 'draft-question', topicId: 'interfaces', topicName: 'Interfaces', difficulty: 'hard',
          type: 'write-method', title: 'Draft restoration', prompt: 'Write a method.', code: '',
          options: [], hintsAvailable: 0, hintsUsed: 0, hintsRevealed: [], draft: 'draft survives a round trip',
          hasResponse: false, feedback: null,
        },
      } }))
      if (path === '/api/sessions/draft-session/draft') return Promise.resolve(response(null, 204))
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    try {
      render(<App />)
      const editor = await screen.findByLabelText('Your C# method attempt')
      await waitFor(() => expect(editor.value).toBe('draft survives a round trip'))
      const user = userEvent.setup()
      await user.clear(editor)
      await user.type(editor, 'public int Count() => 1;')

      await waitFor(() => {
        const save = fetchMock.mock.calls.find(([path]) => path === '/api/sessions/draft-session/draft')
        expect(save?.[1]?.body).toBe(JSON.stringify({ code: 'public int Count() => 1;' }))
      }, { timeout: 2500 })
      expect(await screen.findByText('Draft saved')).toBeTruthy()
    } finally {
      vi.unstubAllGlobals()
    }
  })

  it('keeps the account view available when sign-out fails', async () => {
    const errorMessage = 'The connection was interrupted.'
    const questionTitle = 'Ada’s saved practice'
    const fetchMock = vi.fn((path) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({
        cardsAttempted: 1,
        reviewedCodeCards: 0,
        completedSessions: 0,
        recentAttempts: [{
          id: 'ada-private-attempt',
          questionTitle,
          topicName: 'LINQ',
          difficulty: 'easy',
          questionType: 'fill-blank',
          correct: false,
          reviewed: false,
          hintsUsed: 1,
          explanation: 'Filter the sequence before projecting values.',
          yourAnswer: 'Select',
          referenceSolution: 'Where',
        }],
      }))
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: null }))
      if (path === '/api/auth/logout') return Promise.reject(new Error(errorMessage))
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    try {
      render(<App />)
      expect(await screen.findByText('ada@example.test')).toBeTruthy()
      expect(await screen.findByText(questionTitle)).toBeTruthy()
      const user = userEvent.setup()
      await user.click(screen.getByRole('button', { name: 'Sign out' }))

      const alert = await screen.findByRole('alert')
      expect(alert.textContent).toContain(errorMessage)
      expect(screen.getByText('ada@example.test')).toBeTruthy()
      expect(screen.getByText(questionTitle)).toBeTruthy()
      expect(screen.getByRole('button', { name: 'Sign out' })).toBeTruthy()
      expect(fetchMock.mock.calls.some(([path, options]) => path === '/api/auth/logout' && options?.method === 'POST')).toBe(true)
    } finally {
      vi.unstubAllGlobals()
    }
  })

  it('saves the latest method draft before completing sign-out', async () => {
    let finishDraftSave
    const events = []
    const fetchMock = vi.fn((path, options) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ cardsAttempted: 0, reviewedCodeCards: 0, completedSessions: 0 }))
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: {
        id: 'signout-session', difficulty: 'easy', topicIds: ['methods'], position: 1, total: 1,
        completed: false,
        currentQuestion: {
          id: 'signout-question', topicId: 'methods', topicName: 'Methods & collections', difficulty: 'easy',
          type: 'write-method', title: 'Save before sign-out', prompt: 'Write a method.', code: '',
          options: [], hintsAvailable: 0, hintsUsed: 0, hintsRevealed: [], hasResponse: false, feedback: null,
        },
      } }))
      if (path === '/api/sessions/signout-session/draft') {
        events.push({ type: 'draft', body: options.body })
        return new Promise((resolve) => { finishDraftSave = resolve })
      }
      if (path === '/api/auth/logout') {
        events.push({ type: 'logout' })
        return Promise.resolve(response({ authenticated: false }))
      }
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    try {
      render(<App />)
      const editor = await screen.findByLabelText('Your C# method attempt')
      const user = userEvent.setup()
      await user.type(editor, 'public int Count() => 3;')
      await user.click(screen.getByRole('button', { name: 'Sign out' }))

      await waitFor(() => expect(events.map((event) => event.type)).toEqual(['draft']))
      expect(events[0].body).toBe(JSON.stringify({ code: 'public int Count() => 3;' }))
      expect(fetchMock.mock.calls.some(([path]) => path === '/api/auth/logout')).toBe(false)

      await act(async () => { finishDraftSave(response(null)) })
      await waitFor(() => expect(events.map((event) => event.type)).toEqual(['draft', 'logout']))
    } finally {
      vi.unstubAllGlobals()
    }
  })

  it('keeps the active draft and account when saving before sign-out fails', async () => {
    const errorMessage = 'The draft save was interrupted.'
    const draftCode = 'public int Count() => 3;'
    const events = []
    const fetchMock = vi.fn((path, options) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ cardsAttempted: 0, reviewedCodeCards: 0, completedSessions: 0 }))
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: {
        id: 'failed-save-session', difficulty: 'easy', topicIds: ['methods'], position: 1, total: 1,
        completed: false,
        currentQuestion: {
          id: 'failed-save-question', topicId: 'methods', topicName: 'Methods & collections', difficulty: 'easy',
          type: 'write-method', title: 'Keep this draft', prompt: 'Write a method.', code: '',
          options: [], hintsAvailable: 0, hintsUsed: 0, hintsRevealed: [], hasResponse: false, feedback: null,
        },
      } }))
      if (path === '/api/sessions/failed-save-session/draft') {
        events.push({ type: 'draft', body: options.body })
        return Promise.reject(new Error(errorMessage))
      }
      if (path === '/api/auth/logout') {
        events.push({ type: 'logout' })
        return Promise.resolve(response({ authenticated: false }))
      }
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    try {
      render(<App />)
      const editor = await screen.findByLabelText('Your C# method attempt')
      const user = userEvent.setup()
      await user.type(editor, draftCode)
      await user.click(screen.getByRole('button', { name: 'Sign out' }))

      const alert = await screen.findByRole('alert')
      expect(alert.textContent).toContain(errorMessage)
      expect(screen.getByText('ada@example.test')).toBeTruthy()
      expect(screen.getByLabelText('Your C# method attempt').value).toBe(draftCode)
      expect(events).toEqual([{ type: 'draft', body: JSON.stringify({ code: draftCode }) }])
      expect(fetchMock.mock.calls.some(([path]) => path === '/api/auth/logout')).toBe(false)
    } finally {
      vi.unstubAllGlobals()
    }
  })

  it('hides prior account progress and attempt history after sign-out', async () => {
    const privateTitle = 'Private Ada question'
    const privateExplanation = 'Private explanation from Ada’s attempt.'
    const fetchMock = vi.fn((path) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({
        cardsAttempted: 1,
        reviewedCodeCards: 0,
        completedSessions: 1,
        recentAttempts: [{
          id: 'private-attempt',
          questionTitle: privateTitle,
          topicName: 'LINQ',
          difficulty: 'easy',
          questionType: 'fill-blank',
          correct: false,
          reviewed: false,
          hintsUsed: 1,
          explanation: privateExplanation,
          yourAnswer: 'Select',
          referenceSolution: 'Where',
        }],
      }))
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: null }))
      if (path === '/api/auth/logout') return Promise.resolve(response({ authenticated: false }))
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    try {
      render(<App />)
      expect(await screen.findByText('ada@example.test')).toBeTruthy()
      const privateQuestion = await screen.findByText(privateTitle)
      const user = userEvent.setup()
      await user.click(privateQuestion)
      expect(await screen.findByText(privateExplanation)).toBeTruthy()

      await user.click(screen.getByRole('button', { name: 'Sign out' }))
      await waitFor(() => {
        expect(screen.queryByText('ada@example.test')).toBeNull()
        expect(screen.queryByText(privateTitle)).toBeNull()
        expect(screen.queryByText(privateExplanation)).toBeNull()
      })
      const authHeading = screen.getByRole('heading', { name: /Small rounds/ })
      await waitFor(() => expect(document.activeElement).toBe(authHeading))
      expect(fetchMock.mock.calls.some(([path, options]) => path === '/api/auth/logout' && options?.method === 'POST')).toBe(true)
    } finally {
      vi.unstubAllGlobals()
    }
  })

  it('updates the hint count, announces each hint, and stops when hints run out', async () => {
    let hintCalls = 0
    const fetchMock = vi.fn((path) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ cardsAttempted: 0, reviewedCodeCards: 0, completedSessions: 0 }))
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: {
        id: 'hint-session', difficulty: 'easy', topicIds: ['linq'], position: 1, total: 1, completed: false,
        currentQuestion: {
          id: 'hint-question', topicId: 'linq', topicName: 'LINQ', difficulty: 'easy', type: 'fill-blank',
          title: 'Hints have a count', prompt: 'Choose the filter.', code: 'source.Where(...)',
          options: [{ id: 'a', text: 'Where' }, { id: 'b', text: 'Select' }, { id: 'c', text: 'Count' }],
          hintsAvailable: 2, hintsUsed: 0, hintsRevealed: [], hasResponse: false, feedback: null,
        },
      } }))
      if (path === '/api/sessions/hint-session/hint') {
        hintCalls += 1
        return Promise.resolve(response({
          hint: hintCalls === 1 ? 'Keep values that pass the condition.' : 'Where keeps matching values.',
          remaining: 2 - hintCalls,
        }))
      }
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    try {
      render(<App />)
      const user = userEvent.setup()
      const firstButton = await screen.findByRole('button', { name: /Get a hint.*2 left/ })
      await user.click(firstButton)
      expect((await screen.findByRole('status')).textContent).toContain('Keep values that pass the condition.')
      await user.click(screen.getByRole('button', { name: /Another hint.*1 left/ }))
      expect((await screen.findByRole('status')).textContent).toContain('Where keeps matching values.')
      expect(screen.queryByRole('button', { name: /Get a hint|Another hint/ })).toBeNull()
      expect(hintCalls).toBe(2)
    } finally {
      vi.unstubAllGlobals()
    }
  })
})
