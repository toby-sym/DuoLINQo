import { useCallback, useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react'
import { nextOptionIndex } from './option-keyboard.js'
import { applyCodeIndentation } from './code-editor-indentation.js'
import { createDraftSaveQueue } from './draft-save-queue.js'
import { chooseRandomTopics } from './random-topics.js'
import { appVersion } from './version.js'

const TOPICS = [
  { id: 'linq', name: 'LINQ', icon: '↗', tone: 'mint', description: 'Query and shape sequences' },
  { id: 'methods', name: 'Methods & collections', icon: '⌘', tone: 'coral', description: 'Small methods, useful data' },
  { id: 'interfaces', name: 'Interfaces', icon: '◌', tone: 'violet', description: 'Contracts and implementations' },
  { id: 'foundations', name: 'Foundations', icon: '✳', tone: 'sun', description: 'Everyday C# fluency' },
]

const LEVELS = [
  { id: 'mixed', label: 'Mixed', note: 'Questions can span levels' },
  { id: 'easy', label: 'Warm-up', note: 'One clear idea' },
  { id: 'medium', label: 'Steady', note: 'Connect the dots' },
  { id: 'hard', label: 'Stretch', note: 'Think through the edge' },
]

async function api(path, options = {}) {
  const response = await fetch(path, {
    credentials: 'same-origin',
    ...options,
    headers: {
      ...(options.body ? { 'Content-Type': 'application/json' } : {}),
      ...options.headers,
    },
  })
  const data = response.status === 204 ? null : await response.json().catch(() => null)
  if (!response.ok) {
    const errors = data?.errors ? Object.values(data.errors).flat().join(' ') : ''
    throw new Error(data?.detail || data?.message || errors || 'That did not go through. Please try again.')
  }
  return data
}

function Logo({ compact = false }) {
  return (
    <a className={`brand ${compact ? 'brand-compact' : ''}`} href="#top" aria-label="DuoLINQo home">
      <span className="brand-mark" aria-hidden="true"><i /><i /><i /></span>
      <span className="brand-word">Duo<span>LINQ</span>o</span>
    </a>
  )
}

function RecentPractice({ attempts, onRetry, canRetry, busy }) {
  return (
    <section className="recent-practice" aria-labelledby="recent-practice-title">
      <div className="recent-practice-heading">
        <div><span className="mini-label">A SHORT PRACTICE TRAIL</span><h2 id="recent-practice-title">Come back to what you tried.</h2></div>
        <span className="recent-count">{attempts.length} {attempts.length === 1 ? 'recent attempt' : 'recent attempts'}</span>
      </div>
      {attempts.length === 0 ? (
        <p className="recent-empty">Answer a question and its explanation will show up here.</p>
      ) : (
        <ol className="recent-attempts">
          {attempts.map((attempt) => {
            const status = attempt.questionType === 'write-method'
              ? attempt.reviewed ? 'Approach reviewed' : 'Compare approach'
              : attempt.correct ? 'Right answer' : 'Review answer'
            const statusClass = attempt.questionType === 'write-method'
              ? attempt.reviewed ? 'reviewed' : 'unreviewed'
              : attempt.correct ? 'correct' : 'incorrect'
            const difficulty = LEVELS.find((level) => level.id === attempt.difficulty)?.label || 'Mixed'
            const hintLabel = attempt.hintsUsed === 0
              ? 'No hints'
              : `${attempt.hintsUsed} ${attempt.hintsUsed === 1 ? 'hint' : 'hints'} used`

            return (
              <li key={attempt.id}>
                <details className="recent-attempt">
                  <summary>
                    <span className={`attempt-status ${statusClass}`}>{status}</span>
                    <span className="attempt-summary"><b>{attempt.questionTitle}</b><small>{attempt.topicName} · {difficulty}</small></span>
                    <span className="attempt-hints">{hintLabel}</span>
                  </summary>
                  <div className="attempt-review">
                    <p>{attempt.explanation}</p>
                    {attempt.yourAnswer != null && <div className="attempt-answer"><b>Your answer</b>{attempt.questionType === 'write-method' ? <pre><code>{attempt.yourAnswer}</code></pre> : <p>{attempt.yourAnswer}</p>}</div>}
                    {attempt.questionType === 'write-method' && <p className="ungraded-note">This response was not run or automatically graded.</p>}
                    {attempt.referenceSolution && <div className="attempt-answer"><b>Reference answer</b><pre><code>{attempt.referenceSolution}</code></pre></div>}
                    {canRetry
                      ? <button className="secondary-button history-retry" onClick={() => onRetry(attempt.id)} disabled={busy} aria-label={`Try a fresh variation of ${attempt.questionTitle}`}>Try a fresh variation <span>↻</span></button>
                      : <p className="history-retry-note">Finish your paused round before starting another variation.</p>}
                  </div>
                </details>
              </li>
            )
          })}
        </ol>
      )}
    </section>
  )
}

function App() {
  const [identity, setIdentity] = useState(null)
  const [accountLoading, setAccountLoading] = useState(true)
  const [progress, setProgress] = useState(null)
  const [recentAttempts, setRecentAttempts] = useState([])
  const [session, setSession] = useState(null)
  const [screen, setScreen] = useState('home')
  const [authMode, setAuthMode] = useState('register')
  const [showPicker, setShowPicker] = useState(false)
  const [selectedTopics, setSelectedTopics] = useState(TOPICS.map((topic) => topic.id))
  const [difficulty, setDifficulty] = useState('mixed')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [restoreError, setRestoreError] = useState('')
  const [toast, setToast] = useState('')
  const [hints, setHints] = useState([])
  const [selectedOption, setSelectedOption] = useState('')
  const [codeDraft, setCodeDraft] = useState('')
  const [draftSaveState, setDraftSaveState] = useState('idle')
  const enqueueDraftSave = useMemo(() => createDraftSaveQueue((sessionId, code) => api(`/api/sessions/${sessionId}/draft`, {
    method: 'POST',
    body: JSON.stringify({ code }),
  })), [])
  const draftRevision = useRef(0)
  const authHeadingRef = useRef(null)
  const dashboardHeadingRef = useRef(null)
  const questionHeadingRef = useRef(null)
  const answerOptionsRef = useRef(null)
  const codeEditorRef = useRef(null)
  const pendingEditorSelection = useRef(null)
  const leaveEditorOnNextTab = useRef(false)
  const pendingFinalHintFocus = useRef(null)
  const feedbackRef = useRef(null)
  const nextQuestionButtonRef = useRef(null)
  const completeHeadingRef = useRef(null)
  const restoreHeadingRef = useRef(null)
  const pickerTriggerRef = useRef(null)
  const pickerCloseButtonRef = useRef(null)

  const current = session?.currentQuestion
  const submittedOptionText = current?.feedback?.submittedOptionId
    ? current.options?.find((option) => option.id === current.feedback.submittedOptionId)?.text
    : null
  const roundPercent = session?.total ? Math.round((session.position - (current ? 1 : 0)) / session.total * 100) : 0

  const loadAccount = useCallback(async () => {
    setAccountLoading(true)
    setRestoreError('')
    setError('')
    try {
      const who = await api('/api/auth/me')
      if (!who.authenticated) {
        setIdentity(null)
        setProgress(null)
        setRecentAttempts([])
        setSession(null)
        setScreen('home')
        return
      }
      setIdentity(who)
      const [stats, active] = await Promise.all([
        api('/api/progress'),
        api('/api/sessions/current'),
      ])
      setProgress(stats)
      setRecentAttempts(stats.recentAttempts || [])
      setSession(active.session)
      if (active.session) setScreen(active.session.completed ? 'complete' : 'session')
    } catch (problem) {
      setRestoreError(problem.message)
    } finally {
      setAccountLoading(false)
    }
  }, [])

  useEffect(() => { loadAccount() }, [loadAccount])

  useEffect(() => {
    setHints(current?.hintsRevealed || [])
    setSelectedOption(current?.feedback?.submittedOptionId || '')
  }, [current?.id, current?.hintsUsed, current?.feedback?.submittedOptionId])

  useLayoutEffect(() => {
    draftRevision.current += 1
    setCodeDraft(current?.feedback?.submittedCode || current?.draft || '')
    setDraftSaveState(current?.draft != null || current?.feedback?.submittedCode ? 'saved' : 'idle')
  }, [current?.id, current?.draft, current?.feedback?.submittedCode])

  useLayoutEffect(() => {
    if (showPicker) pickerCloseButtonRef.current?.focus()
  }, [showPicker])

  useLayoutEffect(() => {
    const selection = pendingEditorSelection.current
    if (!selection) return
    pendingEditorSelection.current = null
    const editor = codeEditorRef.current
    if (editor && !editor.disabled) editor.setSelectionRange(selection.start, selection.end)
  }, [codeDraft])

  useEffect(() => {
    if (!session?.id || current?.type !== 'write-method' || current.hasResponse || draftSaveState !== 'pending') return undefined
    const revision = draftRevision.current
    const timer = window.setTimeout(() => {
      if (draftRevision.current !== revision) return
      setDraftSaveState('saving')
      enqueueDraftSave(session.id, codeDraft).then(() => {
        if (draftRevision.current === revision) setDraftSaveState('saved')
      }).catch((problem) => {
        if (draftRevision.current === revision) {
          setDraftSaveState('error')
          setError(problem.message)
        }
      })
    }, 700)
    return () => window.clearTimeout(timer)
  }, [session?.id, current?.id, current?.type, current?.hasResponse, codeDraft, draftSaveState, enqueueDraftSave])

  useLayoutEffect(() => {
    if (!session?.id || current?.type !== 'write-method' || current.hasResponse || draftSaveState !== 'pending') return undefined
    const revision = draftRevision.current
    const flushWhenHidden = () => {
      if (document.visibilityState !== 'hidden' || draftRevision.current !== revision) return
      const saveRevision = revision + 1
      draftRevision.current = saveRevision
      setDraftSaveState('saving')
      enqueueDraftSave(session.id, codeDraft).then(() => {
        if (draftRevision.current === saveRevision) setDraftSaveState('saved')
      }).catch((problem) => {
        if (draftRevision.current === saveRevision) {
          setDraftSaveState('error')
          setError(problem.message)
        }
      })
    }
    document.addEventListener('visibilitychange', flushWhenHidden)
    return () => document.removeEventListener('visibilitychange', flushWhenHidden)
  }, [session?.id, current?.id, current?.type, current?.hasResponse, codeDraft, draftSaveState, enqueueDraftSave])

  useEffect(() => {
    if (!toast) return undefined
    const timer = window.setTimeout(() => setToast(''), 2800)
    return () => window.clearTimeout(timer)
  }, [toast])

  useEffect(() => {
    if (accountLoading) return
    if (restoreError) {
      restoreHeadingRef.current?.focus()
      return
    }
    if (screen === 'session') {
      if (current?.feedback?.openResponse && current.feedback.reviewed) nextQuestionButtonRef.current?.focus()
      else if (current?.hasResponse) feedbackRef.current?.focus()
      else questionHeadingRef.current?.focus()
    } else if (screen === 'complete') {
      completeHeadingRef.current?.focus()
    } else if (screen === 'home') {
      (identity ? dashboardHeadingRef : authHeadingRef).current?.focus()
    }
  }, [accountLoading, restoreError, screen, current?.id, current?.hasResponse, current?.feedback?.openResponse, current?.feedback?.reviewed, identity?.email])

  useEffect(() => {
    const pendingFocus = pendingFinalHintFocus.current
    if (!pendingFocus) return
    if (current?.id !== pendingFocus.questionId) {
      pendingFinalHintFocus.current = null
      return
    }
    if (hints.length < pendingFocus.hintCount) return

    pendingFinalHintFocus.current = null
    if (current.type === 'write-method') {
      codeEditorRef.current?.focus()
      return
    }

    const options = [...(answerOptionsRef.current?.querySelectorAll('[role="radio"]:not(:disabled)') || [])]
    const target = options.find((option) => option.dataset.optionId === pendingFocus.selectedOptionId) || options[0]
    target?.focus()
  }, [hints.length, current?.id, current?.type])

  const displayName = useMemo(() => identity?.email?.split('@')[0] || 'there', [identity])

  async function submitAuth(event) {
    event.preventDefault()
    setBusy(true)
    setAccountLoading(true)
    setError('')
    setRestoreError('')
    const form = new FormData(event.currentTarget)
    let authenticated = false
    try {
      const route = authMode === 'register' ? '/api/auth/register' : '/api/auth/login'
      const who = await api(route, {
        method: 'POST',
        body: JSON.stringify({ email: form.get('email'), password: form.get('password') }),
      })
      setIdentity(who)
      authenticated = true
      const [stats, active] = await Promise.all([api('/api/progress'), api('/api/sessions/current')])
      setProgress(stats)
      setRecentAttempts(stats.recentAttempts || [])
      setSession(active.session)
      setScreen(active.session ? (active.session.completed ? 'complete' : 'session') : 'home')
      setError('')
    } catch (problem) {
      if (authenticated) setRestoreError(problem.message)
      else setError(problem.message)
    } finally {
      setBusy(false)
      setAccountLoading(false)
    }
  }

  async function signOut() {
    const shouldSaveDraft = session?.id && current?.type === 'write-method' && !current.hasResponse && draftSaveState !== 'saved'
    setBusy(true)
    setAccountLoading(true)
    try {
      if (shouldSaveDraft) {
        draftRevision.current += 1
        setDraftSaveState('saving')
        await enqueueDraftSave(session.id, codeDraft)
        setDraftSaveState('saved')
      }
      await api('/api/auth/logout', { method: 'POST', body: '{}' })
      setIdentity(null)
      setRestoreError('')
      setError('')
      setSession(null)
      setProgress(null)
      setRecentAttempts([])
      setScreen('home')
    } catch (problem) {
      if (shouldSaveDraft) setDraftSaveState('error')
      setError(problem.message)
    } finally {
      setBusy(false)
      setAccountLoading(false)
    }
  }

  async function startSet(topics = selectedTopics, level = difficulty) {
    if (!identity) return
    setBusy(true)
    setError('')
    try {
      const result = await api('/api/sessions', {
        method: 'POST',
        body: JSON.stringify({ topicIds: topics, difficulty: level }),
      })
      setSession(result.session)
      setScreen(result.session.completed ? 'complete' : 'session')
      setShowPicker(false)
    } catch (problem) {
      setError(problem.message)
    } finally {
      setBusy(false)
    }
  }

  async function surpriseMe() {
    const choice = chooseRandomTopics(TOPICS, 2).map((topic) => topic.id)
    const level = LEVELS[Math.floor(Math.random() * LEVELS.length)].id
    await startSet(choice, level)
  }

  async function revealHint() {
    if (!session || busy || current?.hasResponse) return
    setBusy(true)
    setError('')
    try {
      const result = await api(`/api/sessions/${session.id}/hint`, { method: 'POST', body: '{}' })
      if (result.hint) {
        const hintCount = hints.length + 1
        if (hintCount >= current.hintsAvailable) {
          pendingFinalHintFocus.current = {
            questionId: current.id,
            hintCount,
            selectedOptionId: selectedOption,
          }
        }
        setHints((previous) => [...previous, result.hint])
      }
    } catch (problem) {
      setError(problem.message)
    } finally {
      setBusy(false)
    }
  }

  async function submitChoice() {
    if (!selectedOption || !session) return
    setBusy(true)
    setError('')
    try {
      const result = await api(`/api/sessions/${session.id}/answer`, {
        method: 'POST',
        body: JSON.stringify({ optionId: selectedOption }),
      })
      setSession(result.session)
    } catch (problem) {
      setError(problem.message)
    } finally {
      setBusy(false)
    }
  }

  async function submitCode() {
    if (!session || !codeDraft.trim()) return
    const saveRevision = draftRevision.current + 1
    draftRevision.current = saveRevision
    setBusy(true)
    setError('')
    try {
      if (draftSaveState !== 'saved') {
        setDraftSaveState('saving')
        try {
          await enqueueDraftSave(session.id, codeDraft)
          if (draftRevision.current === saveRevision) setDraftSaveState('saved')
        } catch {
          if (draftRevision.current === saveRevision) setDraftSaveState('error')
        }
      }
      const result = await api(`/api/sessions/${session.id}/code`, {
        method: 'POST',
        body: JSON.stringify({ code: codeDraft }),
      })
      if (draftRevision.current === saveRevision) setDraftSaveState('saved')
      setSession(result.session)
    } catch (problem) {
      if (draftRevision.current === saveRevision) setDraftSaveState('pending')
      setError(problem.message)
    } finally {
      setBusy(false)
    }
  }

  async function markReviewed() {
    if (!session) return
    setBusy(true)
    setError('')
    try {
      const result = await api(`/api/sessions/${session.id}/review`, { method: 'POST', body: '{}' })
      setSession(result.session)
    } catch (problem) {
      setError(problem.message)
    } finally {
      setBusy(false)
    }
  }

  async function tryFreshVariation() {
    if (!session) return
    setBusy(true)
    setError('')
    try {
      const result = await api(`/api/sessions/${session.id}/retry`, { method: 'POST', body: '{}' })
      if (!result.available) {
        setToast(result.message)
        return
      }
      setSession(result.session)
      setToast(result.message)
    } catch (problem) {
      setError(problem.message)
    } finally {
      setBusy(false)
    }
  }

  async function advance() {
    if (!session) return
    setBusy(true)
    setError('')
    try {
      await api(`/api/sessions/${session.id}/advance`, { method: 'POST', body: '{}' })
      const updated = await api(`/api/sessions/${session.id}`)
      setSession(updated)
      setScreen(updated.completed ? 'complete' : 'session')

      api('/api/progress').then((stats) => {
        setProgress(stats)
        setRecentAttempts(stats.recentAttempts || [])
      }).catch((problem) => {
        setError(problem.message)
      })
    } catch (problem) {
      setError(problem.message)
    } finally {
      setBusy(false)
    }
  }
  async function pauseRound() {
    if (busy) return
    const shouldSaveDraft = session?.id
      && current?.type === 'write-method'
      && !current.hasResponse
      && ['pending', 'saving', 'error'].includes(draftSaveState)
    setBusy(true)
    setError('')
    try {
      if (shouldSaveDraft) {
        const saveRevision = draftRevision.current + 1
        draftRevision.current = saveRevision
        setDraftSaveState('saving')
        try {
          await enqueueDraftSave(session.id, codeDraft)
        } catch (problem) {
          if (draftRevision.current === saveRevision) setDraftSaveState('error')
          setError(problem.message)
          return
        }
        if (draftRevision.current === saveRevision) setDraftSaveState('saved')
      }
      setScreen('home')
      const stats = await api('/api/progress')
      setProgress(stats)
      setRecentAttempts(stats.recentAttempts || [])
    } catch (problem) {
      setError(problem.message)
    } finally {
      setBusy(false)
    }
  }

  async function retryPracticeAttempt(attemptId) {
    if (!identity || busy) return
    setBusy(true)
    setError('')
    try {
      const result = await api(`/api/practice-attempts/${attemptId}/retry`, { method: 'POST', body: '{}' })
      if (!result.available) {
        setError(result.message)
        return
      }
      setSession(result.session)
      setScreen('session')
    } catch (problem) {
      setError(problem.message)
    } finally {
      setBusy(false)
    }
  }

  function toggleTopic(id) {
    setSelectedTopics((topics) => topics.includes(id)
      ? topics.filter((topic) => topic !== id)
      : [...topics, id])
  }

  function closePicker() {
    setShowPicker(false)
    pickerTriggerRef.current?.focus()
  }

  function handlePickerKeyDown(event) {
    if (event.key !== 'Escape') return
    event.preventDefault()
    closePicker()
  }

  function handleCodeEditorKeyDown(event) {
    if (event.key === 'Escape' && !event.isComposing) {
      leaveEditorOnNextTab.current = true
      return
    }
    if (event.key === 'Tab' && leaveEditorOnNextTab.current && !event.isComposing) {
      leaveEditorOnNextTab.current = false
      return
    }
    leaveEditorOnNextTab.current = false
    if (event.key !== 'Tab' || event.isComposing) return
    event.preventDefault()
    const editor = event.currentTarget
    const edit = applyCodeIndentation(editor.value, editor.selectionStart, editor.selectionEnd, event.shiftKey)
    if (edit.value === editor.value) return
    pendingEditorSelection.current = { start: edit.selectionStart, end: edit.selectionEnd }
    updateCodeDraft(edit.value)
  }

  function updateCodeDraft(value) {
    draftRevision.current += 1
    setCodeDraft(value)
    setDraftSaveState('pending')
  }

  function navigateOptions(event) {
    const options = [...event.currentTarget.querySelectorAll('[role="radio"]:not(:disabled)')]
    const focusedIndex = options.indexOf(document.activeElement)
    const nextIndex = nextOptionIndex(event.key, focusedIndex, options.length)
    if (nextIndex < 0) return

    event.preventDefault()
    const next = options[nextIndex]
    setSelectedOption(next.dataset.optionId)
    next.focus()
  }

  if (accountLoading) {
    return (
      <div className="page-shell app-shell" id="top">
        <Header />
        <main className="complete-layout" aria-live="polite">
          <div className="eyebrow"><span className="eyebrow-dot" /> YOUR PRACTICE SPACE</div>
          <h1>Finding your<br /><em>place.</em></h1>
          <p className="complete-lead">Checking your saved round and progress…</p>
        </main>
        <Footer />
      </div>
    )
  }

  if (restoreError) {
    return (
      <div className="page-shell app-shell" id="top">
        <Header identity={identity} onSignOut={signOut} busy={busy} />
        <main className="complete-layout" aria-labelledby="restore-heading">
          <div className="eyebrow"><span className="eyebrow-dot" /> YOUR PRACTICE SPACE</div>
          <h1 id="restore-heading" ref={restoreHeadingRef} tabIndex="-1" aria-label="Let’s reconnect to your practice space.">Let’s reconnect to your<br /><em>practice space.</em></h1>
          <p className="complete-lead">We couldn’t confirm your saved progress or in-flight round. Retry to load them; this won’t create or change a session.</p>
          <p className="form-error" role="alert">{restoreError}</p>
          {error && <p className="form-error" role="alert">{error}</p>}
          <button className="primary-button" type="button" onClick={loadAccount} disabled={accountLoading || busy}>{accountLoading ? 'Checking…' : 'Retry saved progress'} <span>↻</span></button>
        </main>
        <Footer />
      </div>
    )
  }

  if (!identity) {
    return (
      <div className="page-shell auth-shell" id="top">
        <Header />
        <main className="auth-layout">
          <section className="hero-copy">
            <div className="eyebrow"><span className="eyebrow-dot" /> A practice arcade for C#</div>
            <h1 ref={authHeadingRef} tabIndex="-1">Small rounds.<br /><em>Real progress.</em></h1>
            <p className="hero-lead">Five thoughtful questions at a time. Learn a pattern, try it out, and leave with one more thing that makes sense.</p>
            <div className="hero-notes">
              <div><span className="note-icon mint-note">↗</span><span><b>Choose your route</b><small>Jump into LINQ, methods, interfaces, or the essentials.</small></span></div>
              <div><span className="note-icon coral-note">✳</span><span><b>Try, then understand</b><small>Hints come first. Clear explanations follow every answer.</small></span></div>
              <div><span className="note-icon violet-note">⌘</span><span><b>Keep your place</b><small>Your rounds and progress stay saved to your account.</small></span></div>
            </div>
            <div className="hero-footnote"><span className="tiny-spark">✦</span> No hearts. No leaderboards. Just practice that adds up.</div>
          </section>
          <section className="auth-card" aria-labelledby="auth-title">
            <div className="auth-card-top"><span className="mini-label">YOUR PRACTICE SPACE</span><span className="csharp-badge">C# <i>01</i></span></div>
            <h2 id="auth-title">{authMode === 'register' ? 'Start with a small win.' : 'Good to see you again.'}</h2>
            <p>{authMode === 'register' ? 'Create an account to save your rounds and pick up where you left off.' : 'Sign in to continue your C# practice.'}</p>
            <div className="auth-tabs" role="group" aria-label="Account access">
              <button className={authMode === 'register' ? 'active' : ''} onClick={() => { setAuthMode('register'); setError('') }} aria-pressed={authMode === 'register'}>Create account</button>
              <button className={authMode === 'login' ? 'active' : ''} onClick={() => { setAuthMode('login'); setError('') }} aria-pressed={authMode === 'login'}>Sign in</button>
            </div>
            <form onSubmit={submitAuth} className="auth-form">
              <label htmlFor="email">Email</label>
              <input id="email" name="email" type="email" autoComplete="email" required placeholder="you@example.com" />
              <div className="password-label"><label htmlFor="password">Password</label>{authMode === 'register' && <span>10+ characters</span>}</div>
              <input id="password" name="password" type="password" autoComplete={authMode === 'register' ? 'new-password' : 'current-password'} minLength={authMode === 'register' ? 10 : undefined} required placeholder="••••••••••" />
              {error && <p className="form-error" role="alert">{error}</p>}
              <button className="primary-button auth-submit" type="submit" disabled={busy}>{busy ? 'One moment…' : authMode === 'register' ? 'Create my account' : 'Sign in'} <span>→</span></button>
            </form>
            <div className="account-foot">Your account keeps your attempts private to you.</div>
          </section>
        </main>
        <Footer />
      </div>
    )
  }

  return (
    <div className="page-shell app-shell" id="top">
      <Header identity={identity} onSignOut={signOut} busy={busy} />
      {screen === 'session' && current ? (
        <main className="session-layout">
          <div className="session-topline">
            <button className="back-button" onClick={pauseRound} disabled={busy}><span>←</span> Pause this round</button>
            <div className="session-counter"><span>{String(session.position).padStart(2, '0')}</span><i>/</i>{String(session.total).padStart(2, '0')} <small>{session.total === 1 ? 'QUESTION' : 'QUESTIONS'}</small></div>
          </div>
          <div
            className="progress-track"
            role="progressbar"
            aria-label="Round progress"
            aria-valuemin={0}
            aria-valuemax={100}
            aria-valuenow={roundPercent}
            aria-valuetext={`${roundPercent}% complete; question ${session.position} of ${session.total}`}
          >
            <span style={{ width: `${roundPercent}%` }} />
          </div>
          {session.total < 5 && <p className="sparse-note" aria-live="polite">The pool is small: {session.total} curated {session.total === 1 ? 'card is' : 'cards are'} available for these filters. Add topics for more variety next time.</p>}
          <section className="question-card">
            <div className="question-meta">
              <span className={`topic-chip tone-${TOPICS.find((topic) => topic.id === current.topicId)?.tone || 'mint'}`}>{current.topicName}</span>
              <span className="difficulty-chip">{LEVELS.find((level) => level.id === current.difficulty)?.label || 'Mixed'}</span>
              <span className="kind-label">{formatType(current.type)}</span>
            </div>
            <h1 id="current-question-title" ref={questionHeadingRef} tabIndex="-1">{current.title}</h1>
            <p id="current-question-prompt" className="question-prompt">{current.prompt}</p>
            {current.code && <pre id="current-question-code" className="code-block"><code>{current.code}</code><span className="code-language">C#</span></pre>}

            {current.type === 'write-method' ? (
              <div className="code-workspace">
                <div className="editor-heading"><span><i className="editor-dot" /> Your scratchpad</span><span>DRAFT SAVES WITH THIS ROUND</span></div>
                <textarea ref={codeEditorRef} aria-label="Your C# method attempt" aria-describedby="current-question-prompt current-question-code editor-keyboard-note" value={codeDraft} onChange={(event) => updateCodeDraft(event.target.value)} onKeyDown={handleCodeEditorKeyDown} onBlur={() => { leaveEditorOnNextTab.current = false }} placeholder="Write a first pass here…" disabled={busy || current.hasResponse} spellCheck="false" />
                <div className="editor-note"><span aria-hidden="true">↳</span><span>Drafts save as you work. Your code is never executed here.</span><span id="editor-keyboard-note">Tab indents; Esc, then Tab leaves the editor.</span><span className={`draft-save-status ${draftSaveState}`} role="status" aria-live="polite">{draftSaveMessage(draftSaveState)}</span></div>
              </div>
            ) : (
              <div ref={answerOptionsRef} className="answer-options" role="radiogroup" aria-labelledby="current-question-title" aria-describedby="current-question-prompt current-question-code" onKeyDown={navigateOptions}>
                {current.options.map((option, index) => (
                  <button
                    className={`option-card ${selectedOption === option.id ? 'selected' : ''} ${current.feedback && option.id === current.feedback.submittedOptionId ? (current.feedback.correct ? 'option-correct' : 'option-wrong') : ''}`}
                    key={option.id}
                    onClick={() => !current.hasResponse && setSelectedOption(option.id)}
                    role="radio"
                    aria-checked={selectedOption === option.id}
                    data-option-id={option.id}
                    tabIndex={selectedOption === option.id || (!selectedOption && index === 0) ? 0 : -1}
                    disabled={current.hasResponse}
                  >
                    <span className="option-key">{String.fromCharCode(65 + index)}</span>
                    <span>{option.text}</span>
                    {current.feedback && option.id === current.feedback.submittedOptionId && <b className="option-mark">{current.feedback.correct ? '✓' : '↺'}</b>}
                  </button>
                ))}
              </div>
            )}

            <div className="hint-area">
              {hints.length > 0 && <div className="hint-list" role="status" aria-live="polite">{hints.map((hint, index) => <p key={`${current.id}-${index}`}><span>HINT {index + 1}</span>{hint}</p>)}</div>}
              {!current.hasResponse && hints.length < current.hintsAvailable && (
                <button className="hint-button" onClick={revealHint} disabled={busy}><span>✧</span> {hints.length ? 'Another hint' : 'Get a hint'} <small>{current.hintsAvailable - hints.length} left</small></button>
              )}
            </div>

            {current.feedback && (
              <div ref={feedbackRef} className={`feedback-card ${current.feedback.openResponse ? 'feedback-open' : current.feedback.correct ? 'feedback-good' : 'feedback-learn'}`} role="region" aria-label="Answer feedback" tabIndex="-1">
                <div className="feedback-heading"><span className="feedback-icon">{current.feedback.openResponse ? '↳' : current.feedback.correct ? '✓' : '↺'}</span><div><b>{current.feedback.openResponse ? 'Compare, then make it yours.' : current.feedback.correct ? 'That’s it.' : 'A useful thing to notice.'}</b><small>{current.feedback.openResponse ? 'This response is for practice, not a score.' : current.feedback.correct ? 'You solved this question.' : 'Your attempt still counts as practice. Use the explanation to learn from it.'}</small></div></div>
                {!current.feedback.openResponse && submittedOptionText && <p><b>Your answer:</b> {submittedOptionText}</p>}
                <p>{current.feedback.explanation}</p>
                {current.feedback.openResponse && current.feedback.reviewCriteria?.length > 0 && (
                  <div className="review-checklist"><span>WHEN YOU COMPARE, LOOK FOR</span>{current.feedback.reviewCriteria.map((criterion) => <div key={criterion}><i>□</i>{criterion}</div>)}</div>
                )}
                <div className="reference-label">REFERENCE APPROACH</div>
                <pre className="reference-code"><code>{current.feedback.referenceSolution}</code></pre>
                {current.feedback.openResponse && !current.feedback.reviewed && <button className="review-button" onClick={markReviewed} disabled={busy}>I reviewed the approach <span>→</span></button>}
              </div>
            )}

            <div className="question-actions">
              {!current.hasResponse ? (
                current.type === 'write-method' ? (
                  <button className="primary-button" onClick={submitCode} disabled={busy || !codeDraft.trim()}>Save my attempt &amp; compare <span>→</span></button>
                ) : (
                  <button className="primary-button" onClick={submitChoice} disabled={busy || !selectedOption}>Check this answer <span>→</span></button>
                )
              ) : (
                <div className="after-answer-actions">
                  {!current.feedback?.correct && (!current.feedback?.openResponse || current.feedback?.reviewed) && current.feedback?.canRetry && <button className="secondary-button" onClick={tryFreshVariation} disabled={busy}>Try a fresh variation <span>↻</span></button>}
                  {(!current.feedback?.openResponse || current.feedback?.reviewed) && <button ref={nextQuestionButtonRef} className="primary-button" onClick={advance} disabled={busy}>{session.position >= session.total ? 'Finish this round' : 'Next question'} <span>→</span></button>}
                  {current.feedback?.openResponse && !current.feedback?.reviewed && <span className="next-note">Compare the reference, then mark it reviewed to continue.</span>}
                  {!current.feedback?.correct && (!current.feedback?.openResponse || current.feedback?.reviewed) && !current.feedback?.canRetry && <span className="next-note" role="status">You’ve tried all the available variations for this concept.</span>}
                </div>
              )}
            </div>
          </section>
          <div className="session-footer-note"><span>✦</span> Each question is a little practice, not a test of your worth.</div>
        </main>
      ) : screen === 'complete' ? (
        <main className="complete-layout">
          <div className="complete-orbit" aria-hidden="true"><span>✦</span><i /><b /></div>
          <div className="eyebrow"><span className="eyebrow-dot" /> ROUND COMPLETE</div>
          <h1 ref={completeHeadingRef} tabIndex="-1">One more thing<br /><em>makes sense.</em></h1>
          <p className="complete-lead">You made space to practice. That is how the pieces start to stick.</p>
          <div className="complete-summary">
            <div><b>{session?.total || 0}</b><span>cards explored</span></div>
            <div><b>{progress?.cardsAttempted || 0}</b><span>questions tried</span></div>
            <div><b>{progress?.reviewedCodeCards || 0}</b><span>code approaches reviewed</span></div>
          </div>
          <button className="primary-button" onClick={() => { setScreen('home'); setSession(null) }}>Back to your space <span>→</span></button>
        </main>
      ) : (
        <main className="dashboard-layout">
          <section className="welcome-row">
            <div><div className="eyebrow"><span className="eyebrow-dot" /> YOUR PRACTICE SPACE</div><h1 ref={dashboardHeadingRef} tabIndex="-1">Hi {displayName}, <em>ready?</em></h1><p>Five questions can make a surprising difference.</p></div>
            <div className="welcome-stamp"><span className="stamp-star">✳</span><span>ONE SMALL<br />WIN AT A TIME</span></div>
          </section>
          <section className="dashboard-grid">
            <div className="play-panel">
              {session && !session.completed ? (
                <section className="resume-card" aria-labelledby="resume-round-title">
                  <div className="resume-card-top"><span className="mini-label">YOUR ROUND IS PAUSED</span><span className="session-size">QUESTION {session.position} OF {session.total}</span></div>
                  <h2 id="resume-round-title">Pick up where<br /><em>you left off.</em></h2>
                  <p>Continue with <b>{current?.title || 'your next question'}</b>{current?.topicName ? ` in ${current.topicName}` : ''}.</p>
                  <button className="primary-button" onClick={() => setScreen('session')}>Continue this round <span>→</span></button>
                </section>
              ) : (
                <>
                  <div className="play-panel-top"><span className="mini-label">PICK UP A NEW THREAD</span><span className="session-size">5 <i>×</i> SMALL CHALLENGES</span></div>
                  <h2>Where should we<br />start today?</h2>
                  <p>Skip the course map. Choose what feels useful right now.</p>
                  <div className="topic-grid">
                    {TOPICS.map((topic) => <button key={topic.id} className={`topic-tile tone-${topic.tone}`} onClick={(event) => { pickerTriggerRef.current = event.currentTarget; setSelectedTopics([topic.id]); setShowPicker(true) }} aria-controls="session-picker" aria-expanded={showPicker}><span className="topic-icon">{topic.icon}</span><b>{topic.name}</b><small>{topic.description}</small><i>↗</i></button>)}
                  </div>
                  <div className="play-actions">
                    <button className="primary-button" onClick={() => startSet(TOPICS.map((topic) => topic.id), 'mixed')} disabled={busy}>Quick play <span>→</span></button>
                    <button className="text-button" onClick={surpriseMe} disabled={busy}>Surprise me <span>✦</span></button>
                    <button className="text-button custom-link" onClick={(event) => { pickerTriggerRef.current = event.currentTarget; setSelectedTopics(TOPICS.map((topic) => topic.id)); setShowPicker((open) => !open) }} aria-controls="session-picker" aria-expanded={showPicker}>Make my own <span>⌄</span></button>
                  </div>
                  <div id="session-picker" className="picker-panel" role="region" aria-labelledby="session-picker-title" onKeyDown={handlePickerKeyDown} hidden={!showPicker}>
                    <div className="picker-title"><b id="session-picker-title">Make a small set</b><button ref={pickerCloseButtonRef} aria-label="Close session picker" onClick={closePicker}>×</button></div>
                    <p>Pick one or more topics and a level. Narrow filters may return fewer than five questions; the set will say when the pool is small.</p>
                    <fieldset className="topic-picker"><legend>TOPICS</legend><div className="picker-topics">{TOPICS.map((topic) => <label key={topic.id} className={selectedTopics.includes(topic.id) ? 'checked' : ''}><input type="checkbox" checked={selectedTopics.includes(topic.id)} onChange={() => toggleTopic(topic.id)} /><span className={`topic-icon tone-${topic.tone}`}>{topic.icon}</span>{topic.name}</label>)}</div></fieldset>
                    {selectedTopics.length === 0 && <p className="picker-empty-state" role="status">Choose at least one topic to build your set.</p>}
                    <fieldset className="level-picker"><legend>CHALLENGE LEVEL</legend>{LEVELS.map((level) => <label key={level.id} className={difficulty === level.id ? 'chosen' : ''}><input type="radio" name="difficulty" checked={difficulty === level.id} onChange={() => setDifficulty(level.id)} /><b>{level.label}</b><small>{level.note}</small></label>)}</fieldset>
                    <button className="primary-button picker-submit" onClick={() => startSet()} disabled={busy || selectedTopics.length === 0}>Build my set <span>→</span></button>
                  </div>
                </>
              )}
            </div>
            <aside className="progress-panel">
              <div className="progress-panel-head"><span className="mini-label">YOUR PRACTICE, OVER TIME</span><span className="progress-orbit">✦</span></div>
              <h2>A little adds up.</h2>
              <p>Progress records practice, not a score. Each answered question counts once, whatever the answer.</p>
              <div className="stats-list">
                <div><span className="stat-number">{progress?.cardsAttempted || 0}</span><span className="stat-description"><b>Questions tried</b><small>Each card counts once, whatever the answer</small></span><i>↗</i></div>
                <div><span className="stat-number">{progress?.reviewedCodeCards || 0}</span><span className="stat-description"><b>Code approaches reviewed</b><small>Your own comparison, never auto-graded</small></span><i>⌘</i></div>
                <div><span className="stat-number">{progress?.completedSessions || 0}</span><span className="stat-description"><b>Rounds finished</b><small>Pick up a round any time</small></span><i>✓</i></div>
              </div>
              <div className="progress-panel-foot"><span className="shield-icon">◈</span> Your practice history is private to your account.</div>
            </aside>
          </section>
          <RecentPractice attempts={recentAttempts} onRetry={retryPracticeAttempt} canRetry={!session || session.completed} busy={busy} />
          <section className="bottom-strip"><span className="strip-mark">D.</span><p><b>How DuoLINQo works</b><span>Try a question → ask for a hint → learn from the explanation → try a new variation.</span></p><span className="strip-arrow">↗</span></section>
        </main>
      )}
      {error && <div className="toast toast-error" role="alert">{error}<button aria-label="Dismiss error" onClick={() => setError('')}>×</button></div>}
      {toast && <div className="toast" role="status">{toast}<button aria-label="Dismiss message" onClick={() => setToast('')}>×</button></div>}
      <Footer />
    </div>
  )
}

function Header({ identity, onSignOut, busy }) {
  return <header className="site-header"><Logo /><div className="header-right"><span className="language-chip"><i /> C# FIRST</span>{identity && <><span className="header-email">{identity.email}</span><button className="signout-button" onClick={onSignOut} disabled={busy}>Sign out</button></>}</div></header>
}

function Footer() {
  return (
    <footer className="site-footer">
      <span>© DuoLINQo <i>·</i> a little practice goes a long way</span>
      <span className="site-footer-tagline">BUILT FOR THE CURIOUS</span>
      <span className="site-footer-version">Version {appVersion}</span>
    </footer>
  )
}

function formatType(type) {
  return ({ 'predict-output': 'PREDICT THE OUTPUT', 'fill-blank': 'FILL A BLANK', 'fix-bug': 'FIX A BUG', 'write-method': 'WRITE A METHOD' })[type] || type?.toUpperCase()
}

function draftSaveMessage(state) {
  return ({ pending: 'Waiting to save', saving: 'Saving draft…', saved: 'Draft saved', error: 'Draft not saved' })[state] || 'No draft yet'
}

export default App
