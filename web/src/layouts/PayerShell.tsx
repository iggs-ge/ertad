import type { ReactNode } from 'react'
import { useLocation } from 'react-router'
import type { Session } from '../api/types'
import { RecoveryDueNotice } from '../components/member/RecoveryDue'
import { helpItems } from './MemberShell'
import { PlacesFrame, type NavItem } from './parts'

/** The household a payer page is about: the one in the address, else the first Active link. */
export function payerHouseholdId(session: Session, pathname: string): number | null {
  const fromPath = /^\/payer\/h\/(\d+)/.exec(pathname)?.[1]
  return fromPath ? Number(fromPath) : (session.payer?.households[0]?.id ?? null)
}

/**
 * A payer abroad (M-12, TECHNICAL 14.5, G-8): Home (the household it pays for, its list and Pay), Orders, Savings, Card and limit, and the bell.
 * Never a member page. With more than one Active link, Home lists them and the other places follow the household in the address.
 */
export function PayerShell({ session, children }: { session: Session; children: ReactNode }) {
  const { pathname } = useLocation()
  const id = payerHouseholdId(session, pathname)
  const places: NavItem[] = [
    {
      to: id && (session.payer?.households.length ?? 0) === 1 ? `/payer/h/${id}` : '/payer',
      text: 'Home',
      icon: 'home',
    },
    ...(id
      ? ([
          { to: `/payer/h/${id}/orders`, text: 'Orders', icon: 'orders' },
          { to: `/payer/h/${id}/savings`, text: 'Savings', icon: 'savings' },
        ] as NavItem[])
      : []),
    { to: '/payer/card', text: 'Card', icon: 'money' },
  ]
  return (
    <PlacesFrame session={session} places={places} menu={helpItems} menuText={session.user?.name}>
      {/* M-1: a payer's recovery code is shown once, on the first payer page after sign-up (kept in memory only; Card makes a new one). */}
      <RecoveryDueNotice />
      {children}
    </PlacesFrame>
  )
}
