import type { ReactNode } from 'react'
import { Link, NavLink } from 'react-router'
import { answersItself, useCases } from '../api/admin'
import type { Session } from '../api/types'
import { Icon, Logo } from '../components/icons'
import { DemoMark, Main, Menu, MenuEnd, MenuLinks, SkipLink, type NavItem } from './parts'

// G-9: Overview, Cases, Suppliers, Catalogue, Areas, Seasons, Payments, Settings.
const main: NavItem[] = [
  { to: '/admin', text: 'Overview', icon: 'numbers' },
  { to: '/admin/cases', text: 'Cases', icon: 'today' },
  { to: '/admin/suppliers', text: 'Suppliers', icon: 'suppliers' },
  { to: '/admin/catalogue', text: 'Catalogue', icon: 'catalogue' },
  { to: '/admin/areas', text: 'Areas', icon: 'areas' },
  { to: '/admin/seasons', text: 'Seasons', icon: 'calendar' },
  { to: '/admin/payments', text: 'Payments', icon: 'money' },
  { to: '/admin/settings', text: 'Settings', icon: 'settings' },
]

/** Desk: everything in a rail at the left, wide pages. Phone: the same in a menu. Rare work, nothing daily. */
export function AdminShell({ session, children }: { session: Session; children: ReactNode }) {
  // As the Overview: only the cases that need the admin; the ones that answer themselves on their date are no work.
  const cases = useCases().data?.filter((c) => !answersItself(c)).length ?? 0
  return (
    <div className="lg:grid lg:min-h-dvh lg:grid-cols-[14rem_minmax(0,1fr)]">
      <SkipLink />
      <aside className="sticky top-0 hidden h-dvh flex-col overflow-y-auto bg-wall px-3 py-4 text-on-wall lg:flex print:!hidden">
        <Link to="/admin" aria-label="Ertad, overview" className="mb-5 inline-flex min-h-11 items-center self-start rounded-lg px-3">
          <Logo />
        </Link>
        <nav aria-label="Main" className="flex-1">
          <ul className="space-y-0.5">
            {main.map((x) => (
              <li key={x.to}>
                <NavLink
                  to={x.to}
                  end={x.to === '/admin'}
                  className="flex min-h-11 items-center gap-3 rounded-lg px-3 font-medium text-on-wall-soft transition-colors duration-150 hover:bg-wall-more hover:text-on-wall aria-[current=page]:bg-wall-more aria-[current=page]:text-on-wall"
                >
                  <Icon name={x.icon} />
                  {x.text}
                  {x.to === '/admin/cases' && cases > 0 && (
                    <span className="ml-auto min-w-6 rounded-full bg-on-wall px-1.5 text-center text-sm leading-6 font-semibold text-wall-ink tabular-nums">
                      <span className="sr-only">, </span>
                      {cases}
                    </span>
                  )}
                </NavLink>
              </li>
            ))}
          </ul>
        </nav>
        <Menu label={`Menu of ${session.user?.name}`} icon="more" text={session.user?.name} place="bottom-16 left-3" className="mt-4">
          <MenuEnd session={session} />
        </Menu>
      </aside>
      <div className="min-w-0">
        <header className="sticky top-0 z-30 flex h-14 items-center bg-wall pr-4 pl-1 text-on-wall lg:hidden print:hidden">
          <Menu label="Menu" place="top-14 left-3">
            <nav aria-label="Main">
              <MenuLinks items={main} />
            </nav>
            <MenuEnd session={session} />
          </Menu>
          <Link to="/admin" aria-label="Ertad, overview" className="inline-flex min-h-11 items-center rounded-lg">
            <Logo />
          </Link>
          {cases > 0 && (
            <Link to="/admin/cases" className="ml-auto inline-flex min-h-11 items-center gap-2 rounded-lg px-3 text-sm font-medium text-on-wall hover:bg-wall-more">
              <Icon name="today" className="size-5" />
              {cases === 1 ? '1 case' : `${cases} cases`}
            </Link>
          )}
        </header>
        <DemoMark session={session} className="px-4 sm:px-6 lg:px-10" />
        <Main className="mx-auto w-full max-w-7xl px-4 pt-5 pb-16 sm:px-6 lg:px-10 lg:pt-8">{children}</Main>
      </div>
    </div>
  )
}
