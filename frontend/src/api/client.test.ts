import { afterEach, expect, it, vi } from 'vitest'
import { api, ApiError, resetCsrf } from './client'

afterEach(() => { resetCsrf(); vi.unstubAllGlobals() })

it('fetches one in-memory CSRF token for concurrent writes and accepts empty successes', async () => {
  const fetch = vi.fn()
    .mockResolvedValueOnce(Response.json({ requestToken: 'test-token' }))
    .mockResolvedValueOnce(new Response(null, { status: 201 }))
    .mockResolvedValueOnce(new Response(null, { status: 204 }))
  vi.stubGlobal('fetch', fetch)
  await expect(Promise.all([api.write('POST', '/projects', {}), api.write('DELETE', '/projects/4')])).resolves.toEqual([undefined, undefined])
  expect(fetch.mock.calls.map(call => call[0])).toEqual(['/api/auth/csrf', '/api/projects', '/api/projects/4'])
  expect(fetch.mock.calls[1][1]).toMatchObject({ headers: { 'X-CSRF-TOKEN': 'test-token' }, credentials: 'same-origin' })
})

it('preserves validation details and status', async () => {
  vi.stubGlobal('fetch', vi.fn().mockResolvedValue(Response.json({ errors: { Name: ['Name is required.'] } }, { status: 400 })))
  await expect(api.get('/projects')).rejects.toMatchObject({ status: 400, problem: { errors: { Name: ['Name is required.'] } } })
})

it('maps transport failures to a network error', async () => {
  vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('fetch failed')))
  await expect(api.get('/projects')).rejects.toBeInstanceOf(ApiError)
})
