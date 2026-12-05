import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import App from './App.jsx'

const response = (data) => ({ ok: true, status: 200, json: async () => data })

describe('account restoration', () => {
  it('keeps the dashboard hidden until saved progress and an active session are loaded', async () => {
    let resolveCurrentSession
    vi.stubGlobal('fetch', vi.fn((path) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ solvedCards: 1, reviewedCodeCards: 0, completedSessions: 0 }))
      if (path === '/api/sessions/current') return new Promise((resolve) => { resolveCurrentSession = resolve })
      throw new Error(`Unexpected request: ${path}`)
    }))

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
            total: 1,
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
              hintsAvailable: 0,
              hintsUsed: 0,
              hintsRevealed: [],
              hasResponse: false,
              feedback: null,
            },
          },
        }))
      })

      expect(await screen.findByRole('heading', { name: 'Restore this saved card' })).toBeTruthy()
      expect(screen.queryByText('Where should we start today?')).toBeNull()
    } finally {
      vi.unstubAllGlobals()
    }
  })

  it('shows account access only after an unauthenticated check completes', async () => {
    vi.stubGlobal('fetch', vi.fn(() => Promise.resolve(response({ authenticated: false }))))
    try {
      render(<App />)
      expect(screen.getByText('Checking your saved round and progress…')).toBeTruthy()
      expect(await screen.findByRole('tab', { name: 'Create account' })).toBeTruthy()
    } finally {
      vi.unstubAllGlobals()
    }
  })

  it('restores an unsent method draft and saves edits to the active round', async () => {
    const fetchMock = vi.fn((path) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ solvedCards: 0, reviewedCodeCards: 0, completedSessions: 0 }))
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
})
