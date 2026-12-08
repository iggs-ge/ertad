import { keepPreviousData, useQuery, useQueryClient } from '@tanstack/react-query'
import { api, type Query } from './client'
import { keys } from './keys'
import type {
  AdminSupplier,
  AdminSupplierRow,
  Amount,
  AreaRow,
  BasketInput,
  BasketRow,
  AdminHousehold,
  Case,
  CategoryInput,
  CategoryRow,
  Day,
  DisputeKind,
  Money,
  Overview,
  PaymentRow,
  PaymentsPage,
  PaymentState,
  ProductInput,
  ProductRow,
  SeasonInput,
  SeasonRow,
  Settings,
  SettingsInput,
  ShopPrice,
  ShopPriceRow,
  Time,
} from './types'
import { useAction } from './useAction'

// TECHNICAL.md 16: everything below /api/admin.

const side = 'admin' as const
const get = <T>(path: string, query?: Query) => api.get<T>(`/admin${path}`, query)
const post = <T>(path: string, body: unknown, key?: string) => api.post<T>(`/admin${path}`, body, key)
const put = <T>(path: string, body: unknown, key: string) => api.put<T>(`/admin${path}`, body, key)
const key = (path: string, query?: Query) => keys.get(side, path, query)

function useGet<T>(path: string, query?: Query, enabled = true) {
  return useQuery({
    queryKey: key(path, query),
    queryFn: () => get<T>(path, query),
    enabled,
    placeholderData: keepPreviousData,
  })
}

type Nothing = Record<string, never>

// ---- overview, cases (A-1, A-2) ----

export const useOverview = (range: { from?: Day; to?: Day } = {}) => useGet<Overview>('/overview', range)
export const useCases = () => useGet<Case[]>('/cases')
/** A case that ends by itself on its date when the admin does nothing (the server sets refundsBy): counted apart, so "needs you" is not more work than there is. */
export const answersItself = (c: Case) => c.refundsBy !== null

function useCaseStep<Input>(path: (input: Input) => string, body: (input: Input) => unknown) {
  return useAction((input: Input, k) => post<Case[]>(path(input), body(input), k), { side, answers: () => key('/cases') })
}

export const useDecideProblem = () =>
  useCaseStep(
    (x: { id: number; quantity: Amount | null; reason: string }) => `/cases/problems/${x.id}/decide`,
    ({ quantity, reason }) => ({ quantity, reason }),
  )
/** Y-8: a mismatch of the nightly reconciliation, after the admin looked at it. */
export const useMismatchDone = () =>
  useCaseStep(
    (id: number) => `/cases/mismatches/${id}/done`,
    () => ({}),
  )
export const usePasswordRequestDone = () =>
  useCaseStep(
    (id: number) => `/cases/password-requests/${id}/done`,
    () => ({}),
  )
export const useMatchWish = () =>
  useCaseStep(
    (x: { id: number; productId: number; amount: Amount }) => `/cases/wishes/${x.id}/match`,
    ({ productId, amount }) => ({ productId, amount }),
  )
export const useCannotGet = () =>
  useCaseStep(
    (x: { id: number; text: string }) => `/cases/wishes/${x.id}/cannot-get`,
    ({ text }) => ({ text }),
  )

// ---- suppliers (A-3) ----

export const useAdminSuppliers = () => useGet<AdminSupplierRow[]>('/suppliers')
export const useAdminSupplier = (id: number) => useGet<AdminSupplier>(`/suppliers/${id}`)
export const useSuspend = (id: number) =>
  useAction((input: { reason: string }, k) => post<AdminSupplier>(`/suppliers/${id}/suspend`, input, k), { side, answers: () => key(`/suppliers/${id}`) })
export const useLift = (id: number) => useAction((_: Nothing, k) => post<AdminSupplier>(`/suppliers/${id}/lift`, {}, k), { side, answers: () => key(`/suppliers/${id}`) })

// ---- catalogue, areas (A-4, A-5). `id: null` = a new one ----

export const useCategories = () => useGet<CategoryRow[]>('/categories')
/** A-4: a new category (`key` null: made from the name, never changed) or a change of one. Kind is fixed once a product uses it. */
export const useSaveCategory = () =>
  useAction(
    ({ isNew, ...body }: CategoryInput & { isNew: boolean }, k) => {
      if (isNew) return post<CategoryRow[]>('/categories', body, k)
      const { key: category, kind: _, ...change } = body
      return put<CategoryRow[]>(`/categories/${category}`, change, k)
    },
    { side, answers: () => key('/categories') },
  )

// ---- seasons (A-9) ----

export const useSeasons = (enabled = true) => useGet<SeasonRow[]>('/seasons', undefined, enabled)
export const useSaveSeason = () =>
  useAction(({ id, ...body }: SeasonInput & { id: number | null }, k) => (id === null ? post<SeasonRow[]>('/seasons', body, k) : put<SeasonRow[]>(`/seasons/${id}`, body, k)), {
    side,
    answers: () => key('/seasons'),
  })

/** Y-9: a household as the admin sees it (business, payer link, captain, linked accounts). */
export const useAdminHousehold = (id: number) => useGet<AdminHousehold>(`/households/${id}`)

export const useProducts = () => useGet<ProductRow[]>('/products')
export const useSaveProduct = () =>
  useAction(({ id, ...body }: ProductInput & { id: number | null }, k) => (id === null ? post<ProductRow>('/products', body, k) : put<ProductRow>(`/products/${id}`, body, k)), { side })
export const useShopPrices = (productId: number, enabled = true) => useGet<ShopPriceRow[]>(`/products/${productId}/shop-prices`, undefined, enabled)
export const useAddShopPrice = () =>
  useAction(({ productId, ...body }: ShopPrice & { productId: number }, k) => post<ShopPriceRow[]>(`/products/${productId}/shop-prices`, body, k), {
    side,
    answers: (_, { productId }) => key(`/products/${productId}/shop-prices`),
  })
export const useDeleteShopPrice = () =>
  useAction((id: number, k) => api.delete(`/admin/shop-prices/${id}`, k), {
    side,
  })

export const useBasketRows = () => useGet<BasketRow[]>('/baskets')
export const useSaveBasket = () => useAction(({ id, ...body }: BasketInput & { id: number }, k) => put<BasketRow>(`/baskets/${id}`, body, k), { side })

export const useAreaRows = () => useGet<AreaRow[]>('/areas')
export const useSaveArea = () =>
  useAction(
    ({ id, ...body }: { id: number | null; name: string; firstDeliveryDay: Day }, k) => (id === null ? post<AreaRow>('/areas', body, k) : put<AreaRow>(`/areas/${id}`, body, k)),
    { side },
  )

// ---- payments, settings (A-6, A-7, A-8) ----

/** G-14: one payout day at a time (`day`), Failed and Pending first. */
export const usePayments = (filter: { state?: PaymentState; day?: Day; limit?: number } = {}) => useGet<PaymentsPage>('/payments', { limit: 200, ...filter })
export const useRetryPayment = () => useAction((id: number, k) => post<PaymentRow>(`/payments/${id}/retry`, {}, k), { side })
/** R-9, test provider only: a card dispute on a taken order, then a decision for one side. */
export const useSimulateDispute = () =>
  useAction(({ orderId, amount, kind }: { orderId: number; amount: Money; kind: DisputeKind }, k) => post<PaymentsPage>(`/payments/orders/${orderId}/dispute`, { amount, kind }, k), { side })
export const useDecideDispute = () =>
  useAction(({ id, forSupplier }: { id: number; forSupplier: boolean }, k) => post<PaymentsPage>(`/payments/disputes/${id}/decide`, { forSupplier }, k), { side })

export const useSettings = () => useGet<Settings>('/settings')
export const useSaveSettings = () =>
  useAction((input: SettingsInput, k) => put<Settings>('/settings', input, k), {
    side,
    answers: () => key('/settings'),
  })

/** A one-time password link for a member or supplier. Shown once. */
export const useMakePasswordLink = () => useAction((email: string, k) => post<{ path: string; expiresAt: Time }>('/password-link', { email }, k), { side, saves: () => false })

/** Demo clock (D-2). Everything can change, so everything is asked again. */
export function useMoveClock() {
  const client = useQueryClient()
  return useAction(
    async (to: 'hour' | 'day' | 'nextEvent', k) => {
      const answer = await post<{ now: Time; text: string }>('/clock', { to }, k)
      void client.invalidateQueries()
      return answer
    },
    { side },
  )
}
