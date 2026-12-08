import type { ReactNode } from 'react'
import { Link, NavLink } from 'react-router'
import type { Session } from '../api/types'
import { Icon, Logo } from '../components/icons'
import { Bell, DemoMark, Main, Menu, MenuEnd, MenuLinks, SkipLink, wallButtonClass, type NavItem } from './parts'
import { v5Live } from '../lib/v5'

// G-9: Auctions, Orders, Money, Profile; bell.
const main: NavItem[] = [
  { to: '/supplier', text: 'Auctions', icon: 'groups' },
  { to: '/supplier/orders', text: 'Orders', icon: 'orders' },
  { to: '/supplier/money', text: 'Money', icon: 'money' },
  { to: '/supplier/profile', text: 'Profile', icon: 'suppliers' },
]

const more: NavItem[] = [
  { to: '/supplier/price-list', text: 'Price list', icon: 'list' },
  ...(v5Live ? [{ to: '/supplier/forecast', text: 'Demand ahead', icon: 'demand' } as const] : []),
  { to: '/supplier/deliveries', text: 'Delivery list', icon: 'deliveries' },
  { to: '/supplier/handover', text: 'Hand over', icon: 'check' },
  { to: '/supplier/problems', text: 'Problems', icon: 'problems' },
  { to: '/help', text: 'Help', icon: 'help' },
]

/** A signed-in supplier. Phone (between two deliveries): header with bell and menu, the four places at the bottom. Desk: the places in the header. */
export function SupplierShell({ session, children }: { session: Session; children: ReactNode }) {
  return (
    <div className="flex min-h-dvh flex-col">
      <SkipLink />
      <header className="sticky top-0 z-30 bg-wall text-on-wall print:hidden">
        <div className="mx-auto flex h-14 max-w-6xl items-center gap-1 pr-2 pl-4 sm:pr-4 sm:pl-6 lg:h-16">
          <Link to="/supplier" aria-label="Ertad, auctions" className="mr-auto rounded-lg py-1 lg:mr-8">
            <Logo />
          </Link>
          <nav aria-label="Main" className="mr-auto hidden lg:block">
            <ul className="flex gap-1">
              {main.map((x) => (
                <li key={x.to}>
                  <NavLink to={x.to} end={x.to === '/supplier'} className={`${wallButtonClass} aria-[current=page]:bg-wall-more`}>
                    {x.text}
                  </NavLink>
                </li>
              ))}
            </ul>
          </nav>
          <Bell unread={session.unread} />
          <Menu label="Menu" text={session.supplier?.name ?? session.user?.name} place="top-14 right-3 lg:top-16 lg:right-[max(1rem,calc(50vw-35rem))]">
            <MenuLinks items={more} />
            <MenuEnd session={session} />
          </Menu>
        </div>
      </header>
      <DemoMark session={session} className="mx-auto max-w-6xl px-4 sm:px-6" />
      <Main className="mx-auto w-full max-w-6xl flex-1 px-4 pt-5 pb-28 sm:px-6 lg:pt-9 lg:pb-16">{children}</Main>
      <nav aria-label="Main" className="fixed inset-x-0 bottom-0 z-30 border-t border-line bg-surface pb-[env(safe-area-inset-bottom)] lg:hidden print:hidden">
        <ul className="mx-auto grid max-w-lg grid-cols-4">
          {main.map((x) => (
            <li key={x.to}>
              <NavLink to={x.to} end={x.to === '/supplier'} className="group flex h-16 flex-col items-center justify-center gap-1 text-xs text-muted aria-[current=page]:font-semibold aria-[current=page]:text-accent">
                <span className="grid h-7 w-12 place-items-center rounded-lg transition-colors duration-150 group-aria-[current=page]:bg-accent-soft">
                  <Icon name={x.icon} className="size-5.5" />
                </span>
                {x.text}
              </NavLink>
            </li>
          ))}
        </ul>
      </nav>
    </div>
  )
}
