import type { ReactNode } from 'react'
import type { Session } from '../api/types'
import { RecoveryDueNotice } from '../components/member/RecoveryDue'
import { PlacesFrame, type NavItem } from './parts'
import { v5Live } from '../lib/v5'

const main: NavItem[] = [
  { to: '/', text: 'Home', icon: 'home' },
  { to: '/groups', text: 'Groups', icon: 'groups' },
  { to: '/want', text: 'I want', icon: 'want' },
  { to: '/list', text: 'My list', icon: 'list' },
  { to: '/orders', text: 'Orders', icon: 'orders' },
]

export const helpItems: NavItem[] = [
  { to: '/how', text: 'How it works', icon: 'info' },
  // Owner feature 7 (M-16): public, so visitors and payers find it too.
  { to: '/prices', text: 'Weekly prices', icon: 'numbers' },
  { to: '/help', text: 'Help', icon: 'help' },
]

/** G-8: Plus only while it is switched on; Captain only for a captain; Payer while a payer link is Active (v5). */
const more = ({ plusOn, household }: Session): NavItem[] => [
  { to: '/savings', text: 'Savings', icon: 'savings' },
  ...(v5Live ? [{ to: '/receipt', text: 'Check a receipt', icon: 'receipt' } as const] : []),
  ...(v5Live && household?.isCaptain ? [{ to: '/captain', text: 'Captain', icon: 'building' } as const] : []),
  { to: '/household', text: 'Household', icon: 'household' },
  ...(v5Live && household?.hasPayer ? [{ to: '/household#payer', text: 'Payer', icon: 'globe' } as const] : []),
  ...(plusOn ? [{ to: '/plus', text: 'Plus', icon: 'star' } as const] : []),
  ...helpItems,
]

/**
 * Members and visitors. Phone: header with bell and menu, the five places at the bottom. Desk: the five places in the header.
 * A visitor, and a member who was removed from a household, have no places yet.
 */
export function MemberShell({ session, children }: { session: Session; children: ReactNode }) {
  const inside = session.household !== null
  return (
    <PlacesFrame session={session} places={inside ? main : null} menu={inside ? more(session) : helpItems} menuText={session.household?.name} highlight="/want">
      {session.household?.recoveryDue && <RecoveryDueNotice />}
      {children}
    </PlacesFrame>
  )
}
