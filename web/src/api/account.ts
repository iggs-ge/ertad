import { useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from './client'
import { keys } from './keys'
import type { Area, Category, DemoPerson, GroupCard, GroupPage, InvitationView, ProductHit, Session, SignUp, SupplierProfile, SupplierSignUp, SupplierTerms } from './types'
import { useAction } from './useAction'

// TECHNICAL.md 13: visitor and account.

/** How often a page with a live auction asks again (TECHNICAL.md 17). Stops while the tab is hidden. */
export const LIVE_MS = 3_000

export const useSession = () => useQuery({ queryKey: keys.session, queryFn: () => api.get<Session>('/session'), refetchInterval: 60_000 })

function useGet<T>(path: string) {
  return useQuery({ queryKey: keys.get('public', path), queryFn: () => api.get<T>(path) })
}

export const useStart = () => useGet<{ areas: Area[]; groups: GroupCard[] }>('/start')
export const useAreas = () => useGet<Area[]>('/areas')
export const useInvitation = (token: string) => useGet<InvitationView>(`/invitations/${encodeURIComponent(token)}`)
export const usePasswordLink = (token: string) => useGet<{ name: string }>(`/password-links/${encodeURIComponent(token)}`)
export const useSupplierProfile = (id: number) => useGet<SupplierProfile>(`/suppliers/${id}`)
export const useSellTerms = () => useGet<SupplierTerms>('/sell/terms')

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
function usePersonAction<Input>(path: string) {
  const client = useQueryClient()
  return useAction(
    async (input: Input, key) => {
      const session = await api.post<Session>(path, input, key)
      client.removeQueries({ predicate: (query) => query.queryKey[0] !== keys.session[0] })
      client.setQueryData(keys.session, session)
      return session
    },
    { side: 'public' },
  )
}

export const useSignUp = () => usePersonAction<SignUp>('/account/sign-up')
export const useSupplierSignUp = () => usePersonAction<SupplierSignUp>('/account/supplier-sign-up')
export const useSignIn = () => usePersonAction<{ email: string; password: string }>('/account/sign-in')
export const useDemoSignIn = () => usePersonAction<{ as: DemoPerson }>('/account/demo')
export const useJoinHousehold = () => usePersonAction<{ token: string; name: string; email: string; password: string }>('/account/join')
export const useAcceptInvitation = () => usePersonAction<{ token: string }>('/account/accept-invitation')
export const useNewPassword = () => usePersonAction<{ token: string; password: string }>('/account/password')

/** The answer is always the same sentence, also for an unknown email (M-1). */
export const useForgotPassword = () =>
  useAction((email: string, k) => api.post<{ text: string }>('/account/forgot', { email }, k), { side: 'public', saves: () => false })

/** Nobody is signed in any more: after "Sign out" and "Delete my account". */
export function useForgetPerson() {
  const client = useQueryClient()
  return async () => {
    await client.refetchQueries({ queryKey: keys.session })
    client.removeQueries({ predicate: (query) => query.queryKey[0] !== keys.session[0] })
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
