import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { api, type Query } from './client'
import { keys } from './keys'
import { whilePending } from './member'
import type {
  CheckoutStart,
  Money,
  OrderPage,
  PayerHome,
  PayerHousehold,
  PayerOrders,
  PayInput,
  PayPage,
  Saved,
  SavingsPage,
  SubscriptionInput,
  WishInput,
} from './types'
import { useAction } from './useAction'

// TECHNICAL.md 14.5: everything below /api/payer. Every household path is an Active link of this payer, else 404.

const side = 'payer' as const
const get = <T>(path: string, query?: Query) => api.get<T>(`/payer${path}`, query)
const post = <T>(path: string, body: unknown, key: string) => api.post<T>(`/payer${path}`, body, key)
const put = <T>(path: string, body: unknown, key: string) => api.put<T>(`/payer${path}`, body, key)
const key = (path: string, query?: Query) => keys.get(side, path, query)
const h = (householdId: number) => `/h/${householdId}`

function useGet<T>(path: string, enabled = true) {
  return useQuery({ queryKey: key(path), queryFn: () => get<T>(path), enabled })
}

export const usePayerHome = () => useGet<PayerHome>('/home')
export const usePayerHousehold = (id: number) => useGet<PayerHousehold>(h(id))
export const usePayerOrders = (id: number) => useGet<PayerOrders>(`${h(id)}/orders`)
export const usePayerOrder = (id: number, orderId: number) => useGet<OrderPage>(`${h(id)}/orders/${orderId}`)
export const usePayerSavings = (id: number) => useGet<SavingsPage>(`${h(id)}/savings`)

/** Back from the hosted page (`checkout`), and while a hold is Pending, asked again every 1 s for at most 30 s, as the member's /pay. */
export const usePayerPay = (id: number, checkout: string | null) =>
  useQuery({
    queryKey: key(`${h(id)}/pay`, { checkout }),
    queryFn: () => get<PayPage>(`${h(id)}/pay`, { checkout }),
    placeholderData: keepPreviousData,
    ...whilePending((page: PayPage) => page.items.some((x) => x.pending) || (checkout !== null && page.checkout?.state === 'open')),
  })

/** Holds on the payer's card after approval; the room is checked by the server (`overLimit`). */
export const usePayerStartPay = () =>
  useAction(({ householdId, ...input }: PayInput & { householdId: number }, k) => post<CheckoutStart>(`${h(householdId)}/pay`, input, k), { side, saves: () => false })

export const usePayerAddWishes = () =>
  useAction(({ householdId, rows }: { householdId: number; rows: WishInput[] }, k) => post<Saved>(`${h(householdId)}/wishes`, { rows }, k), { side })
export const usePayerRemoveWish = () =>
  useAction(({ householdId, id }: { householdId: number; id: number }, k) => post<PayerHousehold>(`${h(householdId)}/wishes/${id}/remove`, {}, k), {
    side,
    answers: (page) => key(h(page.id)),
  })
export const usePayerSubscribe = () =>
  useAction(({ householdId, ...input }: SubscriptionInput & { householdId: number }, k) => post<PayerHousehold>(`${h(householdId)}/subscriptions`, input, k), {
    side,
    answers: (page) => key(h(page.id)),
  })
export const useSetLimit = () =>
  useAction(({ householdId, limit }: { householdId: number; limit: Money }, k) => put<PayerHousehold>(`${h(householdId)}/limit`, { limit }, k), {
    side,
    answers: (page) => key(h(page.id)),
  })
export const useEndLink = () => useAction((householdId: number, k) => post<PayerHome>(`${h(householdId)}/end`, {}, k), { side, answers: () => key('/home') })
/** The same text for every email (no account discovery). */
export const usePayerInvite = () => useAction((input: { email: string; limit: Money }, k) => post<{ text: string }>('/invite', input, k), { side })
export const usePayerAccept = () => useAction((token: string, k) => post<PayerHome>('/accept', { token }, k), { side, answers: () => key('/home') })

export type PayerCardReturn = string | null
/** The foreign test card goes through the hosted page of the test provider (with 3-D Secure, test). */
export const usePayerSaveCard = () => useAction((returnPath: PayerCardReturn, k) => post<CheckoutStart>('/card', { returnPath }, k), { side, saves: () => false })
export const usePayerRemoveCard = () => useAction((_: void, k) => api.delete<PayerHome>('/payer/card', k), { side, answers: () => key('/home') })
