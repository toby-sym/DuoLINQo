import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import App from './App.jsx'

const response = (data, status = 200) => ({ ok: true, status, json: async () => data })

describe('custom session picker', () => {
  it('shows a clear topic-selection prompt and lets the learner continue with a mixed set', async () => {
    const fetchMock = vi.fn((path, options = {}) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ solvedCards: 0, reviewedCodeCards: 0, completedSessions: 0 }))
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: null }))
      if (path === '/api/sessions') {
        expect(JSON.parse(options.body)).toEqual({ topicIds: ['linq'], difficulty: 'mixed' })
        return Promise.resolve(response({
          resumed: false,
          sparse: false,
          session: {
            id: 'picker-session',
            difficulty: 'mixed',
            topicIds: ['linq'],
            position: 1,
            total: 5,
            completed: false,
            currentQuestion: {
              id: 'picker-question',
              topicId: 'linq',
              topicName: 'LINQ',
              difficulty: 'easy',
              type: 'fill-blank',
              title: 'A focused warm-up',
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
      await user.click(await screen.findByRole('button', { name: /Make my own/ }))

      const mixedLevel = screen.getByRole('radio', { name: /Mixed/ })
      expect(mixedLevel.checked).toBe(true)
      const buildButton = screen.getByRole('button', { name: /Build my set/ })
      expect(buildButton.disabled).toBe(false)

      for (const topicName of ['LINQ', 'Methods & collections', 'Interfaces', 'Foundations']) {
        await user.click(screen.getByRole('checkbox', { name: new RegExp(topicName) }))
      }

      expect(buildButton.disabled).toBe(true)
      expect(screen.getByRole('status').textContent).toContain('Choose at least one topic to build your set.')
      expect(fetchMock.mock.calls.some(([path]) => path === '/api/sessions')).toBe(false)

      await user.click(screen.getByRole('checkbox', { name: /LINQ/ }))
      expect(buildButton.disabled).toBe(false)
      expect(screen.queryByText('Choose at least one topic to build your set.')).toBeNull()
      await user.click(buildButton)

      expect(await screen.findByRole('heading', { name: 'A focused warm-up' })).toBeTruthy()
      expect(fetchMock.mock.calls.some(([path]) => path === '/api/sessions')).toBe(true)
    } finally {
      vi.unstubAllGlobals()
    }
  })
})
