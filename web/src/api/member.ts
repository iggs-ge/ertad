import { keepPreviousData, useQuery, useQueryClient } from '@tanstack/react-query'
import { LIVE_MS, useForgetPerson } from './account'
import { api, type Query } from './client'
import { keys } from './keys'
import type {
  AddressInput,
  Amount,
  AreaChange,
  Basket,
  Category,
  CheckoutStart,
  Day,
  DeliveryChoice,
  CaptainAnswer,
  Effect,
  GroupCard,
  HomePage,
  HouseholdInput,
  HouseholdPage,
  ItemInput,
  JoinGroup,
  ListRow,
  Money,
  NewHousehold,
  Notification,
  OrderPage,
  OrdersPage,
  PayerBox,
  PayInput,
  PayPage,
  PlusPage,
  PossibleDay,
  ProblemKind,
  ReceiptCheck,
  ReceiptInput,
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

/** TECHNICAL.md 17: while a provider operation is Pending, every 1 s for at most 30 s; then it stops and the page still says what is pending. */
export const PENDING_MS = 1_000
export const PENDING_FOR_MS = 30_000
/** Per query (a new client has new queries): since when its answer says that something is pending. */
const pendingSince = new WeakMap<object, number>()

/** `pending` says from the answer whether something waits for the provider; the time counts from the first answer that said so. */
export const whilePending = <T>(pending: (data: T) => boolean) => ({
  refetchInterval: (query: { state: { data: T | undefined } }) => {
    if (query.state.data === undefined || !pending(query.state.data)) {
      pendingSince.delete(query)
      return false as const
    }
    const since = pendingSince.get(query) ?? Date.now()
    pendingSince.set(query, since)
    return Date.now() - since < PENDING_FOR_MS ? PENDING_MS : (false as const)
  },
  refetchIntervalInBackground: false,
})

/** Every 3 s while one of the groups is in its live auction (TECHNICAL.md 17). */
const whileLive = (groups: (data: never) => GroupCard[]) => ({
  refetchInterval: (query: { state: { data: unknown } }) =>
    query.state.data !== undefined && groups(query.state.data as never).some((x) => x.state === 'auction') ? LIVE_MS : false,
  refetchIntervalInBackground: false,
})

function householdAnswerOf() {
  return { side, answers: () => key('/household') }
}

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
/** A row the payer added (M-12.4), not yet Ordered. */
export const useRemoveWish = () => useAction((id: number, k) => post<Wish>(`/wishes/${id}/remove`, {}, k), { side })
/** "Keep your wish for next year?" (8.12): the answer is the new Waiting wish. */
export const useNextSeason = () => useAction((id: number, k) => post<Wish>(`/wishes/${id}/next-season`, {}, k), { side })
/** A service Yes: another window of the winner (8.11). `windowFull` names the windows with room. */
export const useChangeWindow = () => useAction(({ id, index }: { id: number; index: number }, k) => post<Wish>(`/wishes/${id}/window`, { index }, k), { side })

// ---- 14.7 receipts: only the typed lines are sent, never the photo ----

/** What the lines would have cost here. Saves nothing. */
export const useCheckReceipt = () => useAction((input: ReceiptInput, k) => post<ReceiptCheck>('/receipts/check', input, k), { side, saves: () => false })
/** Saves the lines as shop-price reports (without the household's name). */
export const useSaveReceipt = () => useAction((input: ReceiptInput, k) => post<ReceiptCheck>('/receipts', input, k), { side })

// ---- 14.6 captain ----

export const useCaptain = () => useGet<CaptainAnswer>('/captain')
const captainAnswer = { side, answers: () => key('/captain') }
export const useStartCaptain = () => useAction((_: void, k) => post<HouseholdPage>('/captain/start', {}, k), householdAnswerOf())
export const useStopCaptain = () => useAction((_: void, k) => post<HouseholdPage>('/captain/stop', {}, k), householdAnswerOf())
/** The neighbour gives its own code; the captain types it. */
export const useHandOn = () => useAction((input: { orderId: number; code: string }, k) => post<CaptainAnswer>('/captain/hand-on', input, k), captainAnswer)
export const useWasHome = () => useAction((input: { dropId: number; text: string }, k) => post<CaptainAnswer>('/captain/was-home', input, k), captainAnswer)

// ---- 14.5 the household's payer ----

export const usePayerBox = () => useGet<PayerBox>('/household/payer')
/** The link to send to the payer, shown once. */
export const usePayerToken = () =>
  useAction((limit: Money | null, k) => post<{ path: string; expiresAt: Time }>('/household/payer/token', { limit }, k), { side, saves: () => true })
export const useAcceptPayer = () => useAction((id: number, k) => post<HouseholdPage>('/household/payer/accept', { id }, k), householdAnswerOf())
export const useEndPayer = () => useAction((_: void, k) => post<HouseholdPage>('/household/payer/end', {}, k), householdAnswerOf())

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

/** `checkout`: back from the hosted page of the test provider; then, and while a hold is Pending, asked again every 1 s for at most 30 s. */
export const usePay = (checkout: string | null) =>
  useQuery({
    queryKey: key('/pay', { checkout }),
    queryFn: () => get<PayPage>('/pay', { checkout }),
    placeholderData: keepPreviousData,
    ...whilePending((page: PayPage) => page.items.some((x) => x.pending) || (checkout !== null && page.checkout?.state === 'open')),
  })

const payAnswer = { side, answers: () => key('/pay', { checkout: null }) }

/** Makes no hold yet: the answer is the address of the hosted page, where the person approves. */
export const useStartPay = () => useAction((input: PayInput, k) => post<CheckoutStart>('/pay', input, k), { side, saves: () => false })
export const useSayNo = () =>
  useAction(({ wishId, keepWish }: { wishId: number; keepWish: boolean }, k) => post<PayPage>(`/pay/${wishId}/no`, { keepWish }, k), payAnswer)
export const useLowerAmount = () =>
  useAction(({ wishId, amount }: { wishId: number; amount: Amount }, k) => post<PayPage>(`/pay/${wishId}/amount`, { amount }, k), payAnswer)
export const useChooseWay = () => useAction(({ wishId, way }: { wishId: number; way: Way }, k) => post<PayPage>(`/pay/${wishId}/way`, { way }, k), payAnswer)
/** M-6.7: the subscription item buys automatically next time, up to this price or the shop price. Needs a saved card (`noSavedCard`). */
export const useNextTime = () => useAction((wishId: number, k) => post<PayPage>(`/pay/${wishId}/next-time`, {}, k), payAnswer)

// ---- 14.3 Orders ----

export const useOrders = () => useGet<OrdersPage>('/orders')
/** Asked again while a refund is on its way to the provider. */
export const useOrder = (id: number) =>
  useQuery({ queryKey: key(`/orders/${id}`), queryFn: () => get<OrderPage>(`/orders/${id}`), ...whilePending((page: OrderPage) => page.refunds.some((x) => x.state === 'onItsWay')) })
export const useOrderAgain = (id: number, enabled = true) => useGet<ListRow[]>(`/orders/${id}/again`, enabled)

const orderAnswer = { side, answers: (page: OrderPage) => key(`/orders/${page.id}`) }

export const useGotIt = () => useAction((id: number, k) => post<OrderPage>(`/orders/${id}/got-it`, {}, k), orderAnswer)
export const useReportProblem = () =>
  useAction(({ id, ...body }: { id: number; kind: ProblemKind; quantity: Amount; text: string }, k) => post<OrderPage>(`/orders/${id}/problem`, body, k), orderAnswer)
export const useRateOrder = () =>
  useAction(({ id, ...body }: { id: number; stars: number; text: string | null }, k) => post<OrderPage>(`/orders/${id}/rating`, body, k), orderAnswer)
export const useCancelOrder = () => useAction((id: number, k) => post<OrderPage>(`/orders/${id}/cancel`, {}, k), orderAnswer)
/** P-14 "Keep it": the new way of a takeover. null = the household's own address or phone. */
/** R-4: accept the part the supplier offered, or decline it (then the claim record decides). */
export const useAnswerPart = () =>
  useAction(({ problemId, accept }: { problemId: number; accept: boolean }, k) => post<OrderPage>(`/problems/${problemId}/part`, { accept }, k), orderAnswer)
export const useKeepOrder = () =>
  useAction(({ id, ...body }: { id: number; address: AddressInput | null; phone: string | null }, k) => post<OrderPage>(`/orders/${id}/keep`, body, k), orderAnswer)
/** A captain-way order the household takes to its own door again (8.10 `OwnDoor`). */
export const useOwnDoor = () =>
  useAction(({ id, ...body }: { id: number; address: AddressInput | null; phone: string | null }, k) => post<OrderPage>(`/orders/${id}/own-door`, body, k), orderAnswer)

// ---- savings ----

export const useSavings = () => useGet<SavingsPage>('/savings')
/** `month` like "2026-12". `enabled` when the person opens the lines. */
export const useSavingsLines = (filter: { month?: string; category?: Category }, enabled = true) =>
  useQuery({ queryKey: key('/savings/lines', filter), queryFn: () => get<SavingsLine[]>('/savings/lines', filter), enabled })

// ---- household, card, Plus ----

export const useHousehold = (enabled = true) => useGet<HouseholdPage>('/household', enabled)

const householdAnswer = householdAnswerOf()

export const useChangeHousehold = () => useAction((input: HouseholdInput, k) => put<HouseholdPage>('/household', input, k), householdAnswer)
/** The preferred way, with the address and phone it needs, asked in place by the list, the Join dialog and the pay page (M-3.9, M-5.7, M-6.6). */
export const useSaveDelivery = () => useAction((input: DeliveryChoice, k) => post<HouseholdPage>('/household/delivery', input, k), householdAnswer)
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
/** A password link for another member of the own household; shown once (M-1). */
export const usePasswordLinkFor = () =>
  useAction((userId: number, k) => post<{ path: string; expiresAt: Time }>(`/household/people/${userId}/password-link`, {}, k), { side, saves: () => false })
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

export type CardReturn = '/household' | '/plus' | '/list' | '/pay' | `/g/${string}` | null

/** Saving a test card goes through the hosted page of the test provider, which comes back to `returnPath`. */
export const useSaveCard = () => useAction((returnPath: CardReturn, k) => post<CheckoutStart>('/card', { returnPath }, k), { side, saves: () => false })
export const useRemoveCard = () => useAction((_: void, k) => api.delete<HouseholdPage>('/member/card', k), householdAnswer)

/** Asked again while a join or renewal charge is Pending. */
export const usePlus = () => useQuery({ queryKey: key('/plus'), queryFn: () => get<PlusPage>('/plus'), ...whilePending((page: PlusPage) => page.charging) })
const plusAnswer = { side, answers: () => key('/plus') }
export const useJoinPlus = () => useAction((_: void, k) => post<PlusPage>('/plus/join', {}, k), plusAnswer)
export const useCancelPlus = () => useAction((_: void, k) => post<PlusPage>('/plus/cancel', {}, k), plusAnswer)

// ---- notifications (12.4): the same paths for members and suppliers ----

export const useNotifications = () => useQuery({ queryKey: keys.get('public', '/notifications'), queryFn: () => api.get<Notification[]>('/notifications') })
/** null = all. */
export const useMarkRead = () => useAction((ids: number[] | null, k) => api.post<{ unread: number }>('/notifications/read', { ids }, k), { side: 'public' })
