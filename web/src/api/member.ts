import { keepPreviousData, useQuery, useQueryClient } from '@tanstack/react-query'
import { LIVE_MS, useForgetPerson } from './account'
import { api, type Query } from './client'
import { keys } from './keys'
import type {
  Amount,
  AreaChange,
  Basket,
  Category,
  CheckoutStart,
  Day,
  Effect,
  GroupCard,
  HomePage,
  HouseholdInput,
  HouseholdPage,
  ItemInput,
  JoinGroup,
  ListRow,
  NewHousehold,
  Notification,
  OrderCard,
  OrderPage,
  PayInput,
  PayPage,
  PlusPage,
  PossibleDay,
  ProblemKind,
  Rhythm,
  Saved,
  SavingsLine,
  SavingsPage,
  Session,
  SubscriptionCard,
  SubscriptionInput,
  SubscriptionPage,
  Time,
  Way,
  Wish,
  WishChange,
  WishInput,
} from './types'
import { useAction } from './useAction'

// TECHNICAL.md 14: everything below /api/member.

const side = 'member' as const
const get = <T>(path: string, query?: Query) => api.get<T>(`/member${path}`, query)
const post = <T>(path: string, body: unknown, key?: string) => api.post<T>(`/member${path}`, body, key)
const put = <T>(path: string, body: unknown, key: string) => api.put<T>(`/member${path}`, body, key)
const key = (path: string, query?: Query) => keys.get(side, path, query)

function useGet<T>(path: string, enabled = true) {
  return useQuery({ queryKey: key(path), queryFn: () => get<T>(path), enabled })
}

/** Every 3 s while one of the groups is in its live auction (TECHNICAL.md 17). */
const whileLive = (groups: (data: never) => GroupCard[]) => ({
  refetchInterval: (query: { state: { data: unknown } }) =>
    query.state.data !== undefined && groups(query.state.data as never).some((x) => x.state === 'auction') ? LIVE_MS : false,
  refetchIntervalInBackground: false,
})

// ---- 14.1 Home, groups ----

export const useHome = () => useQuery({ queryKey: key('/home'), queryFn: () => get<HomePage>('/home'), ...whileLive((x: HomePage) => [...x.live, ...x.groups]) })

/** Keeps the old list on the screen while a filter loads. */
export const useGroups = (filter: { category?: Category; q?: string; sort?: 'closing' | 'saving' | 'households' } = {}) =>
  useQuery({
    queryKey: key('/groups', filter),
    queryFn: () => get<GroupCard[]>('/groups', filter),
    placeholderData: keepPreviousData,
    ...whileLive((x: GroupCard[]) => x),
  })

export const useJoinGroup = () =>
  useAction(({ code, ...body }: JoinGroup & { code: string }, k) => post<Saved>(`/groups/${encodeURIComponent(code)}/join`, body, k), { side })

// ---- wishes ----

export const useWishes = () => useGet<{ needAnswer: Wish[]; active: Wish[]; ended: Wish[] }>('/wishes')

/** Reads a written list. Saves nothing. */
export const useParseList = () => useAction((text: string, k) => post<ListRow[]>('/wishes/parse', { text }, k), { side, saves: () => false })

/** The delivery day that a wish would get. Keeps the old one while the date changes. */
export function usePossibleDay(productId: number | null, neededBy: Day | null) {
  const query = { productId, neededBy }
  return useQuery({
    queryKey: key('/wishes/day', query),
    queryFn: () => get<PossibleDay>('/wishes/day', query),
    enabled: productId !== null,
    placeholderData: (old, before) => (before?.queryKey[2].productId === productId ? old : undefined),
  })
}

export const useAddWishes = () => useAction((rows: WishInput[], k) => post<Saved>('/wishes', { rows }, k), { side })
export const useChangeWish = () => useAction(({ id, ...body }: WishChange & { id: number }, k) => put<Wish>(`/wishes/${id}`, body, k), { side })
/** Leave the group, or cancel a wish that waits. */
export const useLeaveWish = () => useAction((id: number, k) => post<Wish>(`/wishes/${id}/leave`, {}, k), { side })
export const useKeepWish = () => useAction((id: number, k) => post<Wish>(`/wishes/${id}/keep`, {}, k), { side })

// ---- baskets and subscriptions ----

export const useBaskets = () => useGet<Basket[]>('/baskets')
export const useBasket = (id: number) => useGet<Basket>(`/baskets/${id}`)
export const useSubscriptions = () => useGet<SubscriptionCard[]>('/subscriptions')
export const useFirstDays = () => useGet<Record<Rhythm, Day>>('/subscriptions/first-days')
export const useSubscription = (id: number) => useGet<SubscriptionPage>(`/subscriptions/${id}`)

/** What a change would do, in words. Saves nothing. Asked when `input` is there. */
export const useEffectOf = (id: number, input: { action: 'skip' | 'pause' | 'cancel' | 'change'; day?: Day; items?: ItemInput[] } | null) =>
  useQuery({
    queryKey: key(`/subscriptions/${id}/effect`, { input: JSON.stringify(input) }),
    queryFn: () => post<Effect>(`/subscriptions/${id}/effect`, input),
    enabled: input !== null,
    staleTime: 0,
  })

const subscriptionAnswer = { side, answers: (page: SubscriptionPage) => key(`/subscriptions/${page.id}`) }

export const useStartSubscription = () => useAction((input: SubscriptionInput, k) => post<SubscriptionPage>('/subscriptions', input, k), subscriptionAnswer)
export const useChangeSubscription = () =>
  useAction(({ id, ...body }: { id: number; name: string; items: ItemInput[] }, k) => put<SubscriptionPage>(`/subscriptions/${id}`, body, k), subscriptionAnswer)
export const useSkip = () =>
  useAction(({ id, day }: { id: number; day: Day }, k) => post<SubscriptionPage>(`/subscriptions/${id}/skip`, { day }, k), subscriptionAnswer)
export const useUnskip = () =>
  useAction(({ id, day }: { id: number; day: Day }, k) => post<SubscriptionPage>(`/subscriptions/${id}/unskip`, { day }, k), subscriptionAnswer)
/** `until: null` = until resumed. */
export const usePause = () =>
  useAction(({ id, until }: { id: number; until: Day | null }, k) => post<SubscriptionPage>(`/subscriptions/${id}/pause`, { until }, k), subscriptionAnswer)
export const useResume = () => useAction((id: number, k) => post<SubscriptionPage>(`/subscriptions/${id}/resume`, {}, k), subscriptionAnswer)
export const useCancelSubscription = () => useAction((id: number, k) => post<SubscriptionPage>(`/subscriptions/${id}/cancel`, {}, k), subscriptionAnswer)
/** The answer is the new subscription, with a new id. */
export const useStartAgain = () => useAction((id: number, k) => post<SubscriptionPage>(`/subscriptions/${id}/start-again`, {}, k), subscriptionAnswer)
export const useSkipDay = () => useAction((day: Day, k) => post<{ text: string }>(`/days/${day}/skip`, {}, k), { side })
export const useUnskipDay = () => useAction((day: Day, k) => post<{ text: string }>(`/days/${day}/unskip`, {}, k), { side })

// ---- 14.2 Pay (M-6) ----

/** `checkout`: back from the hosted page of the test provider. */
export const usePay = (checkout: string | null) =>
  useQuery({ queryKey: key('/pay', { checkout }), queryFn: () => get<PayPage>('/pay', { checkout }), placeholderData: keepPreviousData })

const payAnswer = { side, answers: () => key('/pay', { checkout: null }) }

/** Makes no hold yet: the answer is the address of the hosted page, where the person approves. */
export const useStartPay = () => useAction((input: PayInput, k) => post<CheckoutStart>('/pay', input, k), { side, saves: () => false })
export const useSayNo = () =>
  useAction(({ wishId, keepWish }: { wishId: number; keepWish: boolean }, k) => post<PayPage>(`/pay/${wishId}/no`, { keepWish }, k), payAnswer)
export const useLowerAmount = () =>
  useAction(({ wishId, amount }: { wishId: number; amount: Amount }, k) => post<PayPage>(`/pay/${wishId}/amount`, { amount }, k), payAnswer)
export const useChooseWay = () => useAction(({ wishId, way }: { wishId: number; way: Way }, k) => post<PayPage>(`/pay/${wishId}/way`, { way }, k), payAnswer)

// ---- 14.3 Orders ----

export const useOrders = () => useGet<{ coming: OrderCard[]; past: OrderCard[] }>('/orders')
export const useOrder = (id: number) => useGet<OrderPage>(`/orders/${id}`)
export const useOrderAgain = (id: number, enabled = true) => useGet<ListRow[]>(`/orders/${id}/again`, enabled)

const orderAnswer = { side, answers: (page: OrderPage) => key(`/orders/${page.id}`) }

export const useGotIt = () => useAction((id: number, k) => post<OrderPage>(`/orders/${id}/got-it`, {}, k), orderAnswer)
export const useReportProblem = () =>
  useAction(({ id, ...body }: { id: number; kind: ProblemKind; quantity: Amount; text: string }, k) => post<OrderPage>(`/orders/${id}/problem`, body, k), orderAnswer)
export const useRateOrder = () =>
  useAction(({ id, ...body }: { id: number; stars: number; text: string | null }, k) => post<OrderPage>(`/orders/${id}/rating`, body, k), orderAnswer)
export const useCancelOrder = () => useAction((id: number, k) => post<OrderPage>(`/orders/${id}/cancel`, {}, k), orderAnswer)

// ---- savings ----

export const useSavings = () => useGet<SavingsPage>('/savings')
/** `month` like "2026-12". `enabled` when the person opens the lines. */
export const useSavingsLines = (filter: { month?: string; category?: Category }, enabled = true) =>
  useQuery({ queryKey: key('/savings/lines', filter), queryFn: () => get<SavingsLine[]>('/savings/lines', filter), enabled })

// ---- household, card, Plus ----

export const useHousehold = () => useGet<HouseholdPage>('/household')

const householdAnswer = { side, answers: () => key('/household') }

export const useChangeHousehold = () => useAction((input: HouseholdInput, k) => put<HouseholdPage>('/household', input, k), householdAnswer)
export const useSaveOn = () => useAction((categories: Category[], k) => put<HouseholdPage>('/household/save-on', { categories }, k), householdAnswer)

/** Step 1 again, for a person who was removed from a household. */
export function useNewHousehold() {
  const client = useQueryClient()
  return useAction(
    async (input: NewHousehold, k) => {
      const session = await post<Session>('/household', input, k)
      client.setQueryData(keys.session, session)
      return session
    },
    { side },
  )
}

/** The link is shown once. */
export const useInvite = () => useAction((_: void, k) => post<{ path: string; expiresAt: Time }>('/household/invitation', {}, k), { side })
export const useRemovePerson = () => useAction((userId: number, k) => post<HouseholdPage>(`/household/people/${userId}/remove`, {}, k), householdAnswer)
/** What a change of area would do. Asked when an area is chosen. */
export const useAreaChange = (areaId: number | null) => useGet<AreaChange>(`/household/area/${areaId}`, areaId !== null)
export const useChangeArea = () => useAction((areaId: number, k) => post<HouseholdPage>('/household/area', { areaId }, k), householdAnswer)

/** What deleting the account would do. */
export const useDeleteEffect = (enabled = true) => useGet<{ refused: string | null; texts: string[] }>('/account', enabled)
export function useDeleteAccount() {
  const forget = useForgetPerson()
  return useAction(
    async (_: void, k) => {
      await post<void>('/account/delete', {}, k)
      await forget()
    },
    { side: 'public' },
  )
}

export type CardReturn = '/household' | '/plus' | '/list' | '/pay' | null

/** Saving a test card goes through the hosted page of the test provider, which comes back to `returnPath`. */
export const useSaveCard = () => useAction((returnPath: CardReturn, k) => post<CheckoutStart>('/card', { returnPath }, k), { side, saves: () => false })
export const useRemoveCard = () => useAction((_: void, k) => api.delete<HouseholdPage>('/member/card', k), householdAnswer)

export const usePlus = () => useGet<PlusPage>('/plus')
const plusAnswer = { side, answers: () => key('/plus') }
export const useJoinPlus = () => useAction((_: void, k) => post<PlusPage>('/plus/join', {}, k), plusAnswer)
export const useCancelPlus = () => useAction((_: void, k) => post<PlusPage>('/plus/cancel', {}, k), plusAnswer)

// ---- notifications (12.4): the same paths for members and suppliers ----

export const useNotifications = () => useQuery({ queryKey: keys.get('public', '/notifications'), queryFn: () => api.get<Notification[]>('/notifications') })
/** null = all. */
export const useMarkRead = () => useAction((ids: number[] | null, k) => api.post<{ unread: number }>('/notifications/read', { ids }, k), { side: 'public' })
