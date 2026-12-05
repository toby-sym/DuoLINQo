export function createDraftSaveQueue(saveDraft) {
  let tail = Promise.resolve()

  return (...args) => {
    const request = tail.catch(() => undefined).then(() => saveDraft(...args))
    tail = request
    return request
  }
}
