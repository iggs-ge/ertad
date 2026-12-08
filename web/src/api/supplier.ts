import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useRef } from 'react'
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
  DropList,
  Forecast,
  HandoverDone,
  Plan,
  PriceListPage,
  PriceRowInput,
  SupplierMoney,
  SupplierOrderPage,
  SupplierOrderRow,
  SupplierOwnProfile,
  SupplierProblem,
  SupplierProblems,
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

// ---- price list (S-8) ----

export const usePriceList = () => useQuery({ queryKey: key('/price-list'), queryFn: () => get<PriceListPage>('/price-list') })

/** `id: null`: a new row. A row saved while an auction is live bids at once (8.8). */
export const useSaveRow = () =>
  useAction(({ id, ...body }: PriceRowInput & { id: number | null }, k) => (id === null ? post<PriceListPage>('/price-list', body, k) : api.put<PriceListPage>(`/supplier/price-list/${id}`, body, k)), {
    side,
    answers: () => key('/price-list'),
  })
export const useSwitchRow = () => useAction(({ id, on }: { id: number; on: boolean }, k) => post<PriceListPage>(`/price-list/${id}/on`, { on }, k), { side, answers: () => key('/price-list') })
/** Its bids stay (7.3). */
export const useDeleteRow = () => useAction((id: number, k) => api.delete<PriceListPage>(`/supplier/price-list/${id}`, k), { side, answers: () => key('/price-list') })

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

/** S-4.2: the delivery list of one day, by drop. Without a day the server takes the next day it has. */
export const useDrops = (day?: Day) =>
  useQuery({
    queryKey: key('/drops', { day }),
    queryFn: () => get<DropList>('/drops', { day }),
    placeholderData: keepPreviousData,
  })

/**
 * The open drop of a delivery code. Asked only when the supplier sends the code, never while it is typed:
 * each wrong code counts against the limit (TECHNICAL.md 10).
 */
export const useFindCode = () => useAction((code: string) => get<CodeHit>(`/codes/${encodeURIComponent(code)}`), { side, saves: () => false })

/** S-4.3: the ticked orders of one drop, with the code the household gave. The unticked ones get a new drop and code. */
export const useHandover = () =>
  useAction(({ dropId, ...body }: { dropId: number; code: string; items: { orderId: number; delivered: number }[] }, k) => post<HandoverDone>(`/drops/${dropId}/handover`, body, k), { side })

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

export const useWithoutCode = () => useDeliveryStep<object>('without-code')
export const useNobodyHome = () => useDeliveryStep<object>('nobody-home')
export const useReady = () => useDeliveryStep<object>('ready')
/** S-9.2: the first name of the worker of one visit; only that household sees it. Due by 10:00 the day before, accepted until the window starts. */
export const useNameWorker = () => useDeliveryStep<{ firstName: string }>('worker')

// ---- problems (S-5) ----

export const useSupplierProblems = () =>
  useQuery({
    queryKey: key('/problems'),
    queryFn: () => get<SupplierProblems>('/problems'),
  })

/** R-4, R-6: accept, offer a part (a smaller quantity) or dispute with a reason. */
export const useAnswerProblem = (id: number) =>
  useAction((input: { answer: 'accept' | 'part' | 'dispute'; quantity: number | null; reason: string | null }, k) => post<SupplierProblem>(`/problems/${id}/answer`, input, k), { side })

// ---- money and plan (S-6) ----

/** How often and how long a pending provider operation is asked again (TECHNICAL.md 17). */
export const PENDING_MS = 1_000
export const PENDING_MAX_MS = 30_000

/** While a Pro charge is pending (`proCharging`), asked again every second for at most 30 s; after that the page still says it is pending. */
export function useSupplierMoney(range: { from?: Day; to?: Day } = {}) {
  const since = useRef<number | null>(null)
  return useQuery({
    queryKey: key('/money', range),
    queryFn: () => get<SupplierMoney>('/money', range),
    placeholderData: keepPreviousData,
    refetchInterval: (query) => {
      if (!query.state.data?.proCharging) {
        since.current = null
        return false
      }
      since.current ??= Date.now()
      return Date.now() - since.current < PENDING_MAX_MS ? PENDING_MS : false
    },
    refetchIntervalInBackground: false,
  })
}

/** Pro: the answer has a checkout of the test provider, and the browser goes there. Free: from the next period. */
export const useChoosePlan = () => useAction((plan: Plan, k) => post<{ checkout: CheckoutStart | null; money: SupplierMoney }>('/plan', { plan }, k), { side })

export const useRemoveCard = () => useAction((_: Nothing, k) => api.delete(`/supplier/card`, k).then(() => undefined), { side })

/** P-22, 8.15: early payout on or off; the answer is the new Money. */
export const useEarlyPayout = () => useAction((on: boolean, k) => post<SupplierMoney>('/early-payout', { on }, k), { side })

/** 6.6: a card-dispute or early-settle debt older than 30 days, paid on the test provider's page. */
export const usePayDebt = () => useAction((chargeId: number, k) => post<CheckoutStart>(`/debts/${chargeId}/pay`, {}, k), { side, saves: () => false })

// ---- forecast (S-10, 15.2) ----

export const useForecast = () => useQuery({ queryKey: key('/forecast'), queryFn: () => get<Forecast>('/forecast') })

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
