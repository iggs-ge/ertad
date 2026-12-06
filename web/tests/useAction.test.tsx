import { QueryClientProvider } from '@tanstack/react-query'
import { act, renderHook, waitFor } from '@testing-library/react'
import { expect, test } from 'vitest'
import { api } from '../src/api/client'
import { keys } from '../src/api/keys'
import { createQueryClient } from '../src/api/queryClient'
import { useAction } from '../src/api/useAction'
import { answer, json, problem } from './app'

function setup(results: (() => Response | Promise<Response>)[]) {
  const calls = answer({ 'POST /member/wishes': () => results.shift()!() })
  const client = createQueryClient()
  const { result } = renderHook(
    () =>
      useAction((input: { amount: number }, key) => api.post<{ id: number }>('/member/wishes', input, key), {
        side: 'member',
        answers: (output) => keys.get('member', `/wishes/${output.id}`),
      }),
    { wrapper: ({ children }) => <QueryClientProvider client={client}>{children}</QueryClientProvider> },
  )
  const send = (amount: number) => act(() => result.current.mutateAsync({ amount }).catch(() => {}))
  return { calls, client, send }
}

const lost = () => Promise.reject(new TypeError('connection lost'))
const saved = () => json({ id: 7 })

test('the same action sent again keeps its key, a new action gets a new one', async () => {
  const { calls, send } = setup([lost, saved, saved])
  await send(10)
  await send(10)
  await send(10)
  const sent = calls.map((x) => x.key)
  expect(sent[0]).toMatch(/^[0-9a-f-]{36}$/)
  expect(sent[1]).toBe(sent[0])
  expect(sent[2]).not.toBe(sent[0])
})

test('another input is another action', async () => {
  const { calls, send } = setup([lost, saved])
  await send(10)
  await send(12)
  expect(calls[1].key).not.toBe(calls[0].key)
})

test('the answer is shown at once, and the rest of the side is asked again', async () => {
  const { client, send } = setup([saved])
  client.setQueryData(keys.get('member', '/home'), {})
  client.setQueryData(keys.get('operator', '/today'), {})
  await send(10)
  expect(client.getQueryData(keys.get('member', '/wishes/7'))).toEqual({ id: 7 })
  await waitFor(() => expect(client.getQueryState(keys.get('member', '/home'))?.isInvalidated).toBe(true))
  expect(client.getQueryState(keys.get('operator', '/today'))?.isInvalidated).toBe(false)
})

test('after a conflict the page is asked again, after a wrong input it is not', async () => {
  const { client, send } = setup([() => problem(400, 'invalid', 'Too much.'), () => problem(409, 'groupClosed', 'Closed.')])
  client.setQueryData(keys.get('member', '/home'), {})
  const old = () => client.getQueryState(keys.get('member', '/home'))?.isInvalidated
  await send(10)
  expect(old()).toBe(false)
  await send(10)
  await waitFor(() => expect(old()).toBe(true))
})
