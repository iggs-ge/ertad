import { QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useEffect } from 'react'
import { MemoryRouter, useLocation } from 'react-router'
import { vi } from 'vitest'
import { createQueryClient } from '../src/api/queryClient'
import type { ErrorCode, Session } from '../src/api/types'
import { App } from '../src/App'
import { ToastProvider } from '../src/components/toast'
import { categories, householdV5, terms } from '../src/pages/dev/v5'

// For the tests of all pages: the whole app at one address, with answers of the API that the test gives.

const visitor: Session = {
  user: null,
  household: null,
  supplier: null,
  unread: 0,
  now: '2026-12-19T06:00:00Z',
  today: '2026-12-19',
  demo: null,
  help: { phone: '+995 555 00 00 00', email: 'help@example.com' },
  plusOn: true,
  plansOn: true,
  terms,
  categories,
  payer: null,
}
const member: Session = {
  ...visitor,
  user: { id: 1, name: 'Nino', role: 'member' },
  household: {
    id: 1,
    name: 'Lomidze family',
    areaId: 1,
    areaName: 'Green Hill',
    prefers: 'door',
    askDelivery: false,
    ...householdV5,
  },
}
export const sessions = {
  visitor,
  member,
  /** Was removed from the household (M-10.3). */
  homeless: { ...member, household: null },
  admin: { ...visitor, user: { id: 2, name: 'Olga', role: 'admin' } },
  payer: { ...visitor, user: { id: 3, name: 'Dato', role: 'payer' }, payer: { id: 1, households: [{ id: 1, name: 'Lomidze family', areaName: 'Green Hill' }], cardSaved: true } },
} satisfies Record<string, Session>

export interface Call {
  method: string
  /** Below /api, with the query. */
  path: string
  body: unknown
  key: string | null
}

export const json = (body: unknown, status = 200) => new Response(status === 204 ? null : JSON.stringify(body), { status })

export const problem = (status: number, code: ErrorCode, detail: string, errors: Record<string, string[]> | null = null) =>
  json({ status, title: detail, detail, code, errors, retryAt: null, wish: null }, status)

/** `'GET /orders'` or `'POST /wishes'`: the body of the answer, or a function that makes a body or a whole Response. */
export type Answers = Record<string, unknown>

/** Puts the answers in place of the API. What is missing is 404. Returns the list of calls, which grows. */
export function answer(answers: Answers) {
  const calls: Call[] = []
  vi.stubGlobal('fetch', async (url: string, init: RequestInit = {}) => {
    const call: Call = {
      method: init.method ?? 'GET',
      path: url.replace(/^\/api/, ''),
      body: typeof init.body === 'string' ? JSON.parse(init.body) : undefined,
      key: new Headers(init.headers).get('Idempotency-Key'),
    }
    calls.push(call)
    const found = answers[`${call.method} ${call.path}`] ?? answers[`${call.method} ${call.path.split('?')[0]}`]
    const result = typeof found === 'function' ? await found(call) : found
    if (result instanceof Response) return result
    return result === undefined ? problem(404, 'notFound', 'Not found.') : json(result)
  })
  return calls
}

function Address({ onChange }: { onChange: (address: string) => void }) {
  const { pathname, search } = useLocation()
  useEffect(() => onChange(pathname + search), [pathname, search, onChange])
  return null
}

export function renderApp(path: string, session: Session, answers: Answers = {}) {
  const calls = answer({ 'GET /session': session, ...answers })
  let address = path
  const arrive = (to: string) => {
    address = to
  }
  const page = render(
    <QueryClientProvider client={createQueryClient()}>
      <ToastProvider>
        <MemoryRouter initialEntries={[path]}>
          <App />
          <Address onChange={arrive} />
        </MemoryRouter>
      </ToastProvider>
    </QueryClientProvider>,
  )
  return { ...page, calls, user: userEvent.setup(), address: () => address }
}
