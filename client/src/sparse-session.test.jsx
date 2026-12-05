import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import App from './App.jsx'

const response = (data, status = 200) => ({ ok: true, status, json: async () => data })

describe('small practice pools', () => {
  it('keeps sparse-pool guidance visible without repeating it in a toast', async () => {
    const fetchMock = vi.fn((path, options = {}) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ cardsAttempted: 0, reviewedCodeCards: 0, completedSessions: 0 }))
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: null }))
      if (path === '/api/sessions') {
        expect(JSON.parse(options.body)).toEqual({
          topicIds: ['linq', 'methods', 'interfaces', 'foundations'],
          difficulty: 'mixed',
        })
        return Promise.resolve(response({
          resumed: false,
          sparse: true,
          session: {
            id: 'sparse-session',
            difficulty: 'mixed',
            topicIds: ['linq', 'methods', 'interfaces', 'foundations'],
            position: 1,
            total: 1,
            completed: false,
            currentQuestion: {
              id: 'sparse-question',
              topicId: 'linq',
              topicName: 'LINQ',
              difficulty: 'easy',
              type: 'fill-blank',
              title: 'A sparse set is still useful',
              prompt: 'Choose the filtering operator.',
              code: 'values.Where(...)',
              options: [{ id: 'where', text: 'Where' }, { id: 'select', text: 'Select' }],
              hintsAvailable: 1,
              hintsUsed: 0,
              hintsRevealed: [],
              hasResponse: false,
              feedback: null,
            },
          },
        }, 201))
      }
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    try {
      render(<App />)
      const user = userEvent.setup()
      await user.click(await screen.findByRole('button', { name: /Quick play/ }))

      expect(await screen.findByRole('heading', { name: 'A sparse set is still useful' })).toBeTruthy()
      const guidance = screen.getByText(/The pool is small: 1 curated card is available for these filters\./)
      expect(guidance.textContent).toContain('The pool is small: 1 curated card is available for these filters.')
      expect(guidance.textContent).toContain('Add topics for more variety next time.')
      expect(guidance.getAttribute('aria-live')).toBe('polite')
      expect(screen.queryByRole('status')).toBeNull()
    } finally {
      vi.unstubAllGlobals()
    }
  })
})
