import { Suspense } from 'react'
import { Navigate, Outlet, useLocation, useOutletContext } from 'react-router'
import { useSession } from '../api/account'
import type { Household, Role, Session } from '../api/types'
import { Logo } from '../components/icons'
import { ErrorBoundary, ErrorState, Skeleton } from '../components/ui'
import { AdminShell } from './AdminShell'
import { MemberShell } from './MemberShell'
import { PayerShell } from './PayerShell'
import { SupplierShell } from './SupplierShell'

/** Waits for the session, then shows the frame of this person. Pages read it with `useMe`. */
export function AppShell() {
  const query = useSession()
  const { pathname } = useLocation()
  const session = query.data
  if (!session) {
    return (
      <>
        <header className="flex h-14 items-center bg-wall px-4 text-on-wall">
          <Logo />
        </header>
        <main className="mx-auto max-w-2xl px-4 pt-8">{query.isError ? <ErrorState error={query.error} onRetry={() => void query.refetch()} /> : <Skeleton />}</main>
      </>
    )
  }
  const role = session.user?.role
  const Shell = role === 'admin' ? AdminShell : role === 'supplier' ? SupplierShell : role === 'payer' ? PayerShell : MemberShell
  return (
    <Shell session={session}>
      <ErrorBoundary key={pathname}>
        <Suspense fallback={<Skeleton />}>
          <Outlet context={session} />
        </Suspense>
      </ErrorBoundary>
    </Shell>
  )
}

/** The session, on every page inside AppShell. */
export const useMe = () => useOutletContext<Session>()

/** On pages behind MemberGate there is always a household. */
export const useMyHousehold = () => useMe().household as Household

/** /sign-in?to= brings the person back here (M-1.8). */
function ToSignIn() {
  const { pathname, search } = useLocation()
  return <Navigate replace to={`/sign-in?to=${encodeURIComponent(pathname + search)}`} />
}

/** Pages of a household. A member who was removed goes through step 1 again (M-10.3). `orSupplier`: a supplier may come in too (notifications). */
export function MemberGate({ withoutHousehold = false, orSupplier = false }: { withoutHousehold?: boolean; orSupplier?: boolean }) {
  const session = useMe()
  if (!session.user) return <ToSignIn />
  if (orSupplier && (session.user.role === 'supplier' || session.user.role === 'payer')) return <Outlet context={session} />
  if (session.user.role !== 'member') return <Navigate replace to={homeOf(session.user.role)} />
  if (!session.household && !withoutHousehold) return <Navigate replace to="/start" />
  return <Outlet context={session} />
}

/** Where each role starts. */
export const homeOf = (role: Role) => (role === 'admin' ? '/admin' : role === 'supplier' ? '/supplier' : role === 'payer' ? '/payer' : '/')

/** Pages of one role that is not a member: a supplier or the admin. Someone else goes to their own start. */
export function RoleGate({ only }: { only: 'supplier' | 'admin' | 'payer' }) {
  const session = useMe()
  if (!session.user) return <ToSignIn />
  if (session.user.role !== only) return <Navigate replace to={homeOf(session.user.role)} />
  return <Outlet context={session} />
}
