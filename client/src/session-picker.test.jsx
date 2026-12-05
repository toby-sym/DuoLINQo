import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import App from './App.jsx'

const response = (data, status = 200) => ({ ok: true, status, json: async () => data })

describe('custom session picker', () => {
  it('shows a clear topic-selection prompt and lets the learner continue with a mixed set', async () => {
    const fetchMock = vi.fn((path, options = {}) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ cardsAttempted: 0, reviewedCodeCards: 0, completedSessions: 0 }))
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
      const makeOwnButton = await screen.findByRole('button', { name: /Make my own/ })
      const picker = document.getElementById('session-picker')
      expect(makeOwnButton.getAttribute('aria-expanded')).toBe('false')
      expect(makeOwnButton.getAttribute('aria-controls')).toBe('session-picker')
      expect(picker.hidden).toBe(true)

      await user.click(makeOwnButton)
      const closeButton = screen.getByRole('button', { name: 'Close session picker' })
      expect(makeOwnButton.getAttribute('aria-expanded')).toBe('true')
      expect(picker.hidden).toBe(false)
      expect(document.activeElement).toBe(closeButton)
      const topicGroup = screen.getByRole('group', { name: 'TOPICS' })
      expect(topicGroup).toBeTruthy()
      expect(topicGroup.contains(screen.getByRole('checkbox', { name: /LINQ/ }))).toBe(true)

      await user.click(closeButton)
      expect(makeOwnButton.getAttribute('aria-expanded')).toBe('false')
      expect(picker.hidden).toBe(true)
      expect(document.activeElement).toBe(makeOwnButton)

      const linqTile = screen.getByRole('button', { name: /LINQ/ })
      await user.click(linqTile)
      expect(picker.hidden).toBe(false)
      expect(document.activeElement).toBe(closeButton)
      await user.click(closeButton)
      expect(picker.hidden).toBe(true)
      expect(document.activeElement).toBe(linqTile)

      await user.click(makeOwnButton)
      expect(document.activeElement).toBe(closeButton)
      await user.tab()
      expect(document.activeElement).toBe(screen.getByRole('checkbox', { name: /LINQ/ }))
      await user.keyboard('{Escape}')
      expect(picker.hidden).toBe(true)
      expect(document.activeElement).toBe(makeOwnButton)
      await user.click(makeOwnButton)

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

  it('starts Surprise Me with the uniformly sampled topic pair and challenge level', async () => {
    let surpriseRequest
    const fetchMock = vi.fn((path, options = {}) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ cardsAttempted: 0, reviewedCodeCards: 0, completedSessions: 0 }))
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: null }))
      if (path === '/api/sessions') {
        surpriseRequest = JSON.parse(options.body)
        return Promise.resolve(response({
          resumed: false,
          sparse: false,
          session: {
            id: 'surprise-session',
            difficulty: 'hard',
            topicIds: ['interfaces', 'methods'],
            position: 1,
            total: 5,
            completed: false,
            currentQuestion: {
              id: 'surprise-question',
              topicId: 'interfaces',
              topicName: 'Interfaces',
              difficulty: 'hard',
              type: 'predict-output',
              title: 'A surprise challenge',
              prompt: 'What does this implementation return?',
              code: 'return value;',
              options: [{ id: 'one', text: '1' }, { id: 'two', text: '2' }],
              hintsAvailable: 0,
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

    const randomValues = [0.9, 0.1, 0.9, 0.9]
    const randomSpy = vi.spyOn(Math, 'random').mockImplementation(() => randomValues.shift() ?? 0.5)

    try {
      render(<App />)
      fireEvent.click(await screen.findByRole('button', { name: /Surprise me/ }))

      await waitFor(() => expect(surpriseRequest).toEqual({ topicIds: ['interfaces', 'methods'], difficulty: 'hard' }))
      expect(randomSpy).toHaveBeenCalledTimes(4)
    } finally {
      randomSpy.mockRestore()
      vi.unstubAllGlobals()
    }
  })

  it('gives the error toast dismiss button a useful accessible name', async () => {
    const fetchMock = vi.fn((path) => {
      if (path === '/api/auth/me') return Promise.resolve(response({ authenticated: true, email: 'ada@example.test' }))
      if (path === '/api/progress') return Promise.resolve(response({ cardsAttempted: 0, reviewedCodeCards: 0, completedSessions: 0 }))
      if (path === '/api/sessions/current') return Promise.resolve(response({ session: null }))
      if (path === '/api/sessions') {
        return Promise.resolve({ ok: false, status: 503, json: async () => ({ detail: 'The practice set could not load.' }) })
      }
      throw new Error(`Unexpected request: ${path}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    try {
      render(<App />)
      const user = userEvent.setup()
      await user.click(await screen.findByRole('button', { name: /Quick play/ }))
      const alert = await screen.findByRole('alert')
      expect(alert.textContent).toContain('The practice set could not load.')
      await user.click(within(alert).getByRole('button', { name: 'Dismiss error' }))
      expect(screen.queryByRole('alert')).toBeNull()
    } finally {
      vi.unstubAllGlobals()
    }
  })
})
