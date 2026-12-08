import type { ErrorCode, Problem } from './types'

export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly problem: Problem | null,
  ) {
    super(problem?.detail ?? problem?.title ?? `Request failed (${status})`)
  }

  get code(): ErrorCode | null {
    return this.problem?.code ?? null
  }
}

/** The server could not be reached (fetch failed). Any other TypeError is a mistake in the page's code, not the network. */
export class NetworkError extends Error {}

export type Query = Record<string, string | number | boolean | null | undefined>

async function send(path: string, init: RequestInit): Promise<{ response: Response; text: string }> {
  try {
    const response = await fetch(`/api${path}`, init)
    return { response, text: await response.text() }
  } catch (error) {
    throw new NetworkError(error instanceof Error ? error.message : String(error), { cause: error })
  }
}

async function request<T>(method: string, path: string, body?: unknown, key?: string): Promise<T> {
  // An id from the address that is not a number cannot exist: the server is not asked.
  if (/\/NaN(\/|\?|$)/.test(path)) throw new ApiError(404, null)
  const headers: Record<string, string> = {}
  if (body !== undefined) headers['Content-Type'] = 'application/json'
  if (key) headers['Idempotency-Key'] = key
  const { response, text } = await send(path, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) })
  if (!response.ok) {
    let problem: Problem | null = null
    try {
      problem = JSON.parse(text)
    } catch {
      // not a problem document
    }
    throw new ApiError(response.status, problem)
  }
  return (text ? JSON.parse(text) : undefined) as T
}

/**
 * `key` is the Idempotency-Key of one action of the person. `useAction` makes it and keeps it when the action is sent again.
 * Calls that save nothing (previews) can leave it out.
 */
export const api = {
  get: <T>(path: string, query: Query = {}) => {
    const params = new URLSearchParams()
    for (const [name, value] of Object.entries(query)) if (value != null && value !== '') params.set(name, String(value))
    return request<T>('GET', params.size ? `${path}?${params}` : path)
  },
  post: <T>(path: string, body: unknown, key: string = crypto.randomUUID()) => request<T>('POST', path, body, key),
  put: <T>(path: string, body: unknown, key: string) => request<T>('PUT', path, body, key),
  delete: <T = void>(path: string, key: string) => request<T>('DELETE', path, undefined, key),
}
