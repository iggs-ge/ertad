import { keepPreviousData, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from './client'
import { keys } from './keys'
import type {
  Area,
  Category,
  DemoPerson,
  GroupPage,
  InvitationView,
  PayerInvitationView,
  PayerSignUp,
  PricesPage,
  SharePage,
  StartPage,
  ProductHit,
  Session,
  SignedUp,
  SignUp,
  SupplierProfile,
  SupplierSignUp,
  SellDemand,
  SupplierTerms,
} from './types'
import { useAction } from './useAction'

// TECHNICAL.md 13: visitor and account.

/** How often a page with a live auction asks again (TECHNICAL.md 17). Stops while the tab is hidden. */
export const LIVE_MS = 3_000

export const useSession = () =>
  useQuery({
    queryKey: keys.session,
    queryFn: () => api.get<Session>('/session'),
    refetchInterval: 60_000,
  })

function useGet<T>(path: string) {
  return useQuery({
    queryKey: keys.get('public', path),
    queryFn: () => api.get<T>(path),
  })
}

export const useStart = (areaId?: number) => useGet<StartPage>(areaId === undefined ? '/start' : `/start?areaId=${areaId}`)
/** M-16: the weekly prices of an area; without `areaId` the first one. Keeps the old rows while another area loads. */
export const usePrices = (areaId?: number) =>
  useQuery({
    queryKey: keys.get('public', '/prices', { areaId }),
    queryFn: () => api.get<PricesPage>('/prices', { areaId }),
    placeholderData: keepPreviousData,
  })
/** M-15: the public share page of a group. */
export const useSharePage = (code: string) => useGet<SharePage>(`/share/${encodeURIComponent(code)}`)
export const useAreas = () => useGet<Area[]>('/areas')
/**
 * A link that works once (invitation, password link). Its key is outside every side and kept when the person changes (usePersonAction),
 * so the action that uses it up does not ask for it again: that would answer 404 while the page goes on. Asked once per visit.
 */
const onceLink = 'once-link'
function useOnceLink<T>(path: string) {
  return useQuery({
    queryKey: [onceLink, path],
    queryFn: () => api.get<T>(path),
    staleTime: Infinity,
  })
}

export const useInvitation = (token: string) => useOnceLink<InvitationView>(`/invitations/${encodeURIComponent(token)}`)
export const usePasswordLink = (token: string) => useOnceLink<{ name: string }>(`/password-links/${encodeURIComponent(token)}`)
/** A household's invitation to its payer (/send-home/:token); never the address or members. */
export const usePayerInvitation = (token: string) => useOnceLink<PayerInvitationView>(`/payer-invitations/${encodeURIComponent(token)}`)
export const useSupplierProfile = (id: number) => useGet<SupplierProfile>(`/suppliers/${id}`)
export const useSellTerms = () => useGet<SupplierTerms>('/sell/terms')
export const useSellDemand = () => useGet<SellDemand>('/sell/demand')

/** Asks again every 3 s while its auction is live. */
export function useGroupPage(code: string) {
  const path = `/groups/${encodeURIComponent(code)}`
  return useQuery({
    queryKey: keys.get('public', path),
    queryFn: () => api.get<GroupPage>(path),
    refetchInterval: (query) => (query.state.data?.state === 'auction' ? LIVE_MS : false),
    refetchIntervalInBackground: false,
  })
}

/** Search in the catalogue, in English and Georgian. Asks from the first letter on, or with a category. */
export function useProductSearch({ q = '', category, limit = 20 }: { q?: string; category?: Category; limit?: number }) {
  const query = { q: q.trim(), category, limit }
  return useQuery({
    queryKey: keys.get('public', '/products', query),
    queryFn: () => api.get<ProductHit[]>('/products', query),
    enabled: query.q !== '' || category !== undefined,
  })
}

/** Another person or another household: nothing of the old one may stay on the screen. */
function usePersonAction<Input, Output = Session>(path: string, sessionOf: (output: Output) => Session = (output) => output as Session, keepCode = false) {
  const client = useQueryClient()
  return useAction(
    async (input: Input, key) => {
      const output = await api.post<Output>(path, input, key)
      client.removeQueries({
        predicate: (query) => query.queryKey[0] !== keys.session[0] && query.queryKey[0] !== onceLink,
      })
      // Kept in memory only, for the first page of the new account, which another shell shows (M-1).
      if (keepCode) client.setQueryData(freshCode, (output as SignedUp).recoveryCode)
      client.setQueryData(keys.session, sessionOf(output))
      return output
    },
    { side: 'public' },
  )
}

/** A new account, or a new password by the recovery code: the answer holds the recovery code, shown once (`RecoveryCodeNotice`, M-1). */
const useSignedUp = <Input>(path: string) => usePersonAction<Input, SignedUp>(path, (output) => output.session)

/** v5 (M-1): a member's recovery code is kept in memory (useFreshRecoveryCode) and shown after the first join or saved list. */
export const useSignUp = () => usePersonAction<SignUp, SignedUp>('/account/sign-up', (output) => output.session, true)
/** A payer abroad (M-12.1): with `token` the household's link is accepted at once. Payers see their recovery code at once. */
export const usePayerSignUp = () => usePersonAction<PayerSignUp, SignedUp>('/account/payer-sign-up', (output) => output.session, true)
export const useSupplierSignUp = () => usePersonAction<SupplierSignUp, SignedUp>('/account/supplier-sign-up', (output) => output.session, true)

const freshCode = ['fresh-recovery-code'] as const
/** The recovery code of a supplier or payer account made just now, until "I saved it" (M-1). Never asked from the server. */
export function useFreshRecoveryCode() {
  const client = useQueryClient()
  const { data } = useQuery({
    queryKey: freshCode,
    queryFn: () => null as string | null,
    enabled: false,
    staleTime: Infinity,
    gcTime: Infinity,
  })
  return [data ?? null, () => client.setQueryData(freshCode, null)] as const
}
export const useSignIn = () => usePersonAction<{ email: string; password: string }>('/account/sign-in')
export const useDemoSignIn = () => usePersonAction<{ as: DemoPerson }>('/account/demo')
export const useJoinHousehold = () => useSignedUp<{ token: string; name: string; email: string; password: string }>('/account/join')
export const useAcceptInvitation = () => usePersonAction<{ token: string }>('/account/accept-invitation')
export const useNewPassword = () => usePersonAction<{ token: string; password: string }>('/account/password')
/** "Forgot password" with email and recovery code: signed in at once, the used code replaced by a new one. */
export const useRecover = () => useSignedUp<{ email: string; code: string; password: string }>('/account/recover')

/** A new recovery code (member in Household, supplier on Profile); the old one stops working. The code is in the answer only. */
export const useNewRecoveryCode = (side: 'member' | 'supplier' | 'payer') => useAction((_: void, k) => api.post<{ code: string }>('/account/recovery-code', {}, k), { side })

/** A payer's first recovery code, made from a reminder on any payer page: kept in memory, where the shell shows it once (RecoveryDueNotice). */
export function useFirstPayerRecoveryCode() {
  const client = useQueryClient()
  const make = useNewRecoveryCode('payer')
  return [make, () => make.mutate(undefined, { onSuccess: (x) => client.setQueryData(freshCode, x.code) })] as const
}

/** The answer is always the same sentence, also for an unknown email (M-1). */
export const useForgotPassword = () => useAction((email: string, k) => api.post<{ text: string }>('/account/forgot', { email }, k), { side: 'public', saves: () => false })

/** Nobody is signed in any more: after "Sign out" and "Delete my account". */
export function useForgetPerson() {
  const client = useQueryClient()
  return async () => {
    await client.refetchQueries({ queryKey: keys.session })
    client.removeQueries({
      predicate: (query) => query.queryKey[0] !== keys.session[0],
    })
  }
}

export function useSignOut() {
  const forget = useForgetPerson()
  return useAction(
    async (_: void, key) => {
      await api.post<void>('/account/sign-out', {}, key)
      await forget()
    },
    { side: 'public' },
  )
}
