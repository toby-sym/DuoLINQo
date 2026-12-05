import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import App from './App.jsx'

const response = (data) => ({ ok: true, status: 200, json: async () => data })

describe('answer keyboard navigation in the practice UI', () => {
  it('moves focus and selection with arrows, Home, and End', async () => {
    const fetchMock = vi.fn((path) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ cardsAttempted: 0, reviewedCodeCards: 0, completedSessions: 0 }))
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: {
        id: 'keyboard-session',
        difficulty: 'easy',
        topicIds: ['linq'],
        position: 1,
        total: 1,
        completed: false,
        currentQuestion: {
          id: 'keyboard-question',
          topicId: 'linq',
          topicName: 'LINQ',
          difficulty: 'easy',
          type: 'fill-blank',
          title: 'Navigate choices with keys',
          prompt: 'Choose the filtering operator.',
          code: 'values.Where(...)',
          options: [
            { id: 'where', text: 'Where' },
            { id: 'select', text: 'Select' },
            { id: 'count', text: 'Count' },
          ],
          hintsAvailable: 0,
          hintsUsed: 0,
          hintsRevealed: [],
          hasResponse: false,
          feedback: null,
        },
      } }))
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    try {
      render(<App />)
      const user = userEvent.setup()
      const questionHeading = await screen.findByRole('heading', { name: 'Navigate choices with keys' })
      await waitFor(() => expect(document.activeElement).toBe(questionHeading))
      const choices = screen.getByRole('radiogroup', { name: 'Navigate choices with keys' })
      expect(choices.getAttribute('aria-describedby')).toBe('current-question-prompt current-question-code')
      expect(document.getElementById('current-question-code').textContent).toContain('values.Where')
      expect(document.getElementById('current-question-prompt').textContent).toBe('Choose the filtering operator.')
      const first = await screen.findByRole('radio', { name: /Where/ })
      const second = screen.getByRole('radio', { name: /Select/ })
      const third = screen.getByRole('radio', { name: /Count/ })

      first.focus()
      await user.keyboard('{ArrowDown}')
      expect(document.activeElement).toBe(second)
      expect(second.getAttribute('aria-checked')).toBe('true')

      await user.keyboard('{End}')
      expect(document.activeElement).toBe(third)
      expect(third.getAttribute('aria-checked')).toBe('true')

      await user.keyboard('{Home}')
      expect(document.activeElement).toBe(first)
      expect(first.getAttribute('aria-checked')).toBe('true')

      await user.keyboard('{ArrowUp}')
      expect(document.activeElement).toBe(third)
      expect(third.getAttribute('aria-checked')).toBe('true')
      expect(fetchMock.mock.calls.some(([path]) => path.includes('/answer'))).toBe(false)
    } finally {
      vi.unstubAllGlobals()
    }
  })

  it('indents and dedents code with Tab without leaving the scratchpad', async () => {
    const fetchMock = vi.fn((path) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ cardsAttempted: 0, reviewedCodeCards: 0, completedSessions: 0 }))
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: {
        id: 'indent-session',
        difficulty: 'medium',
        topicIds: ['methods'],
        position: 1,
        total: 1,
        completed: false,
        currentQuestion: {
          id: 'indent-question',
          topicId: 'methods',
          topicName: 'Methods & collections',
          difficulty: 'medium',
          type: 'write-method',
          title: 'Indent the method body',
          prompt: 'Write a method body.',
          code: 'static int Count()',
          options: [],
          hintsAvailable: 0,
          hintsUsed: 0,
          hintsRevealed: [],
          hasResponse: false,
          feedback: null,
          draft: null,
        },
      } }))
      if (path === '/api/sessions/indent-session/draft') return Promise.resolve(response(null, 204))
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    try {
      render(<App />)
      const user = userEvent.setup()
      const editor = await screen.findByRole('textbox', { name: 'Your C# method attempt' })
      fireEvent.change(editor, { target: { value: 'return 1;' } })
      editor.focus()
      editor.setSelectionRange(0, 0)

      fireEvent.keyDown(editor, { key: 'Tab' })
      await waitFor(() => expect(editor.value).toBe('    return 1;'))
      await waitFor(() => expect(editor.selectionStart).toBe(4))
      expect(document.activeElement).toBe(editor)

      fireEvent.keyDown(editor, { key: 'Tab', shiftKey: true })
      await waitFor(() => expect(editor.value).toBe('return 1;'))
      await waitFor(() => expect(editor.selectionStart).toBe(0))
      expect(document.activeElement).toBe(editor)

      await user.keyboard('{Escape}{Tab}')
      expect(document.activeElement).toBe(screen.getByRole('button', { name: /Save my attempt & compare/ }))
    } finally {
      vi.unstubAllGlobals()
    }
  })

  it('describes the coding scratchpad with the prompt and C# snippet', async () => {
    const fetchMock = vi.fn((path) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ cardsAttempted: 0, reviewedCodeCards: 0, completedSessions: 0, recentAttempts: [] }))
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: {
        id: 'editor-session',
        difficulty: 'medium',
        topicIds: ['methods'],
        position: 1,
        total: 1,
        completed: false,
        currentQuestion: {
          id: 'editor-question',
          topicId: 'methods',
          topicName: 'Methods & collections',
          difficulty: 'medium',
          type: 'write-method',
          title: 'Write a total method',
          prompt: 'Write a method that returns the total.',
          code: 'static int Total(int[] values) { }',
          options: [],
          hintsAvailable: 2,
          hintsUsed: 0,
          hintsRevealed: [],
          hasResponse: false,
          feedback: null,
          draft: null,
        },
      } }))
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    try {
      render(<App />)
      const editor = await screen.findByRole('textbox', { name: 'Your C# method attempt' })
      expect(editor.getAttribute('aria-describedby')).toBe('current-question-prompt current-question-code editor-keyboard-note')
      expect(document.getElementById('current-question-prompt').textContent).toContain('returns the total')
      expect(document.getElementById('current-question-code').textContent).toContain('static int Total')
      expect(document.getElementById('editor-keyboard-note').textContent).toBe('Tab indents; Esc, then Tab leaves the editor.')
    } finally {
      vi.unstubAllGlobals()
    }
  })
})
