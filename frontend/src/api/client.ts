type Problem = { title?: string; detail?: string; errors?: Record<string, string[]> }
type Method = 'POST' | 'PUT' | 'PATCH' | 'DELETE'
const messages: Record<number, string> = {
  400: 'Check the information and try again.',
  401: 'Sign in to continue.',
  403: 'You do not have permission for this action.',
  404: 'This item is missing or unavailable to your account.',
  409: 'This change conflicts with an existing item.',
  429: 'The server is busy. Wait a moment and try again.',
}

export class ApiError extends Error {
  constructor(public status: number, public problem?: Problem) {
    super(status === 0 ? 'Could not reach the server. Check your connection and retry.' :
      status >= 500 ? 'The server could not complete the request. Try again shortly.' :
        messages[status] ?? 'The request could not be completed.')
  }
}
let csrf: Promise<string> | undefined
let sessionRevision = 0
let onUnauthorized: (() => void) | undefined

export function onSessionExpired(listener: () => void) {
  onUnauthorized = listener
  return () => { if (onUnauthorized === listener) onUnauthorized = undefined }
}

async function request<T>(path: string, init: RequestInit = {}, protectedRequest = true): Promise<T> {
  const revision = sessionRevision
  let response: Response
  try {
    response = await fetch('/api' + path, { ...init, credentials: 'same-origin' })
  } catch (error) {
    if (init.signal?.aborted) throw error
    throw new ApiError(0)
  }
  const isJson = (response.headers.get('content-type') ?? '').includes('json')
  if (!response.ok) {
    if (response.status === 401 && protectedRequest && revision === sessionRevision) onUnauthorized?.()
    throw new ApiError(response.status, isJson ? await response.json().catch(() => undefined) : undefined)
  }
  return (response.status === 204 || !isJson ? undefined : await response.json()) as T
}

function csrfToken() {
  if (csrf) return csrf
  const pending = request<{ requestToken: string }>('/auth/csrf', { cache: 'no-store' }, false)
    .then(result => result.requestToken)
    .catch(error => {
      if (csrf === pending) csrf = undefined
      throw error
    })
  csrf = pending
  return pending
}

export function resetCsrf() {
  sessionRevision++
  csrf = undefined
}

export async function refreshCsrf() {
  resetCsrf()
  await csrfToken()
}

export const api = {
  get<T>(path: string, signal?: AbortSignal, requiresSession = true) {
    return request<T>(path, { signal }, requiresSession)
  },
  async write<T = void>(method: Method, path: string, body?: object, requiresSession = true) {
    const token = await csrfToken()
    try {
      return await request<T>(path, {
        method,
        headers: { 'X-CSRF-TOKEN': token, ...(body ? { 'Content-Type': 'application/json' } : {}) },
        body: body ? JSON.stringify(body) : undefined,
      }, requiresSession)
    } catch (error) {
      if (error instanceof ApiError && error.problem?.title === 'A valid CSRF token is required.') csrf = undefined
      throw error
    }
  },
}
