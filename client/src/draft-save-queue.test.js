import { describe, expect, it, vi } from 'vitest'
import { createDraftSaveQueue } from './draft-save-queue.js'

function deferred() {
  let resolve
  let reject
  const promise = new Promise((resolvePromise, rejectPromise) => {
    resolve = resolvePromise
    reject = rejectPromise
  })
  return { promise, resolve, reject }
}

describe('draft save queue', () => {
  it('saves edits in order so an older request cannot overwrite the latest draft', async () => {
    const firstRequest = deferred()
    const saveDraft = vi.fn()
      .mockReturnValueOnce(firstRequest.promise)
      .mockResolvedValueOnce(undefined)
    const enqueue = createDraftSaveQueue(saveDraft)

    const firstSave = enqueue('session-1', 'first')
    const latestSave = enqueue('session-1', 'latest')
    await Promise.resolve()
    await Promise.resolve()

    expect(saveDraft).toHaveBeenCalledTimes(1)
    expect(saveDraft).toHaveBeenNthCalledWith(1, 'session-1', 'first')

    firstRequest.resolve()
    await Promise.all([firstSave, latestSave])

    expect(saveDraft).toHaveBeenCalledTimes(2)
    expect(saveDraft).toHaveBeenNthCalledWith(2, 'session-1', 'latest')
  })

  it('continues with the latest draft after an earlier save fails', async () => {
    const saveDraft = vi.fn()
      .mockRejectedValueOnce(new Error('temporary failure'))
      .mockResolvedValueOnce(undefined)
    const enqueue = createDraftSaveQueue(saveDraft)

    const firstSave = enqueue('session-1', 'older')
    const latestSave = enqueue('session-1', 'newer')

    await expect(firstSave).rejects.toThrow('temporary failure')
    await expect(latestSave).resolves.toBeUndefined()
    expect(saveDraft).toHaveBeenNthCalledWith(2, 'session-1', 'newer')
  })
})
