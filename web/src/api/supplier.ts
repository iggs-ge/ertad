import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { LIVE_MS } from './account'
import { api, type Query } from './client'
import { keys } from './keys'
import type {
  AuctionPage,
  AuctionsPage,
  BidInput,
  BidPreview,
  CheckoutStart,
  CodeHit,
  Day,
  Plan,
  SupplierMoney,
  SupplierOrderPage,
  SupplierOrderRow,
  SupplierOwnProfile,
  SupplierProblem,
  SupplierProfileChange,
} from './types'
import { useAction } from './useAction'

// TECHNICAL.md 15: everything below /api/supplier. Each change answers with the new state of its page.

const side = 'supplier' as const
const get = <T>(path: string, query?: Query) => api.get<T>(`/supplier${path}`, query)
const post = <T>(path: string, body: unknown, key?: string) => api.post<T>(`/supplier${path}`, body, key)
const key = (path: string, query?: Query) => keys.get(side, path, query)

/** For the steps without a body: `mutate({})`. */
type Nothing = Record<string, never>

// ---- auctions (S-2, S-3) ----

/** Every 3 s while one of its auctions is live (TECHNICAL.md 17). */
export function useAuctions() {
  return useQuery({
    queryKey: key('/auctions'),
    queryFn: () => get<AuctionsPage>('/auctions'),
    refetchInterval: (query) => (query.state.data && query.state.data.live.length > 0 ? LIVE_MS : false),
    refetchIntervalInBackground: false,
  })
}

/** Every 3 s while the auction is live. */
export function useAuction(groupId: number) {
  const path = `/auctions/${groupId}`
  return useQuery({
    queryKey: key(path),
    queryFn: () => get<AuctionPage>(path),
    refetchInterval: (query) => (query.state.data?.state === 'auction' ? LIVE_MS : false),
    refetchIntervalInBackground: false,
  })
}

/** What a bid would mean, before it is placed. Saves nothing. */
export const usePreviewBid = (groupId: number) => useAction((input: BidInput, k) => post<BidPreview>(`/auctions/${groupId}/preview`, input, k), { side, saves: () => false })

export const usePlaceBid = (groupId: number) => useAction((input: BidInput, k) => post<AuctionPage>(`/auctions/${groupId}/bid`, input, k), { side, answers: () => key(`/auctions/${groupId}`) })

// ---- orders and deliveries (S-4) ----

export const useSupplierOrders = () =>
  useQuery({
    queryKey: key('/orders'),
    queryFn: () =>
      get<{
        toAccept: SupplierOrderRow[]
        active: SupplierOrderRow[]
        past: SupplierOrderRow[]
        waitingForPayout: SupplierOrderRow[]
      }>('/orders'),
  })

export const useSupplierOrder = (id: number) =>
  useQuery({
    queryKey: key(`/orders/${id}`),
    queryFn: () => get<SupplierOrderPage>(`/orders/${id}`),
  })

function useOrderStep<Input>(id: number, step: string) {
  return useAction((input: Input, k) => post<SupplierOrderPage>(`/orders/${id}/${step}`, input, k), { side, answers: (x) => key(`/orders/${x.id}`) })
}

export const useAcceptOrder = (id: number) => useOrderStep<Nothing>(id, 'accept')
export const useDeclineOrder = (id: number) => useOrderStep<Nothing>(id, 'decline')
export const useCannotDeliver = (id: number) => useOrderStep<{ reason: string }>(id, 'cannot-deliver')

/**
 * The order of a delivery code. Asked only when the supplier sends the code, never while it is typed:
 * each wrong code counts against the limit (TECHNICAL.md 10).
 */
export const useFindCode = () => useAction((code: string) => get<CodeHit>(`/codes/${encodeURIComponent(code)}`), { side, saves: () => false })

/** One delivery of an order: `orderId` is the household's order, the answer is the supplier order. */
function useDeliveryStep<Input>(step: string) {
  return useAction(
    (input: Input & { orderId: number }, k) => {
      const { orderId, ...body } = input
      return post<SupplierOrderPage>(`/deliveries/${orderId}/${step}`, body, k)
    },
    { side, answers: (x) => key(`/orders/${x.id}`) },
  )
}

export const useHandover = () => useDeliveryStep<{ code: string; delivered: number }>('handover')
export const useWithoutCode = () => useDeliveryStep<object>('without-code')
export const useNobodyHome = () => useDeliveryStep<object>('nobody-home')
export const useReady = () => useDeliveryStep<object>('ready')

// ---- problems (S-5) ----

export const useSupplierProblems = () =>
  useQuery({
    queryKey: key('/problems'),
    queryFn: () => get<SupplierProblem[]>('/problems'),
  })

export const useAnswerProblem = (id: number) => useAction((input: { accept: boolean; reason: string | null }, k) => post<SupplierProblem>(`/problems/${id}/answer`, input, k), { side })

// ---- money and plan (S-6) ----

export const useSupplierMoney = (range: { from?: Day; to?: Day } = {}) =>
  useQuery({
    queryKey: key('/money', range),
    queryFn: () => get<SupplierMoney>('/money', range),
    placeholderData: keepPreviousData,
  })

/** Pro: the answer has a checkout of the test provider, and the browser goes there. Free: from the next period. */
export const useChoosePlan = () => useAction((plan: Plan, k) => post<{ checkout: CheckoutStart | null; money: SupplierMoney }>('/plan', { plan }, k), { side })

export const useRemoveCard = () => useAction((_: Nothing, k) => api.delete(`/supplier/card`, k).then(() => undefined), { side })

// ---- profile (S-7) ----

export const useOwnProfile = () =>
  useQuery({
    queryKey: key('/profile'),
    queryFn: () => get<SupplierOwnProfile>('/profile'),
  })

export const useSaveProfile = () => useAction((input: SupplierProfileChange, k) => api.put<SupplierOwnProfile>('/supplier/profile', input, k), { side, answers: () => key('/profile') })

/** Opens the test provider's page for a payout account (S-1.2). */
export const useConnectPayout = () =>
  useAction((_: Nothing, k) => post<CheckoutStart>('/payout-account', {}, k), {
    side,
    saves: () => false,
  })
