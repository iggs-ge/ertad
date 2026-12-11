import { useQuery } from '@tanstack/react-query'
import { api } from './client'
import { keys } from './keys'
import type { TestCheckout } from './types'
import { useAction } from './useAction'

// TECHNICAL.md 14.4: the hosted page of the test provider. Any signed-in person, only own checkouts.

const path = (id: string) => `/test-provider/checkouts/${encodeURIComponent(id)}`

export const useCheckout = (id: string) => useQuery({ queryKey: keys.get('public', path(id)), queryFn: () => api.get<TestCheckout>(path(id)) })

/** The answer says where the browser goes back to. */
export const useApproveCheckout = () =>
  useAction(({ id, ...input }: { id: string; saveCard: boolean; threeDs: boolean }, k) => api.post<{ returnPath: string }>(`${path(id)}/approve`, input, k), { side: 'public' })
export const useDeclineCheckout = () => useAction((id: string, k) => api.post<{ returnPath: string }>(`${path(id)}/decline`, {}, k), { side: 'public' })
