import type { ReactNode } from 'react'
import { Link, NavLink } from 'react-router'
import type { Session } from '../api/types'
import { Icon, Logo } from '../components/icons'
import { ButtonLink } from '../components/ui'
import { DemoMark, Main, Menu, MenuEnd, MenuLinks, SkipLink, wallButtonClass, type NavItem } from './parts'

const main: NavItem[] = [
  { to: '/', text: 'Home', icon: 'home' },
  { to: '/groups', text: 'Groups', icon: 'groups' },
  { to: '/want', text: 'I want', icon: 'want' },
  { to: '/list', text: 'My list', icon: 'list' },
  { to: '/orders', text: 'Orders', icon: 'orders' },
]

const help: NavItem[] = [
  { to: '/how', text: 'How it works', icon: 'info' },
  { to: '/help', text: 'Help', icon: 'help' },
]

/** G-8: Plus only while it is switched on. */
const more = (plusOn: boolean): NavItem[] => [
  { to: '/savings', text: 'Savings', icon: 'savings' },
  { to: '/household', text: 'Household', icon: 'household' },
  ...(plusOn ? [{ to: '/plus', text: 'Plus', icon: 'star' } as const] : []),
  ...help,
]

/**
 * Members and visitors. Phone: header with bell and menu, the five places at the bottom. Desk: the five places in the header.
 * A visitor, and a member who was removed from a household, have no places yet.
 */
export function MemberShell({ session, children }: { session: Session; children: ReactNode }) {
  const inside = session.household !== null
  return (
    <div className="flex min-h-dvh flex-col">
      <SkipLink />
      <header className="sticky top-0 z-30 bg-wall text-on-wall print:hidden">
        <div className="mx-auto flex h-14 max-w-6xl items-center gap-1 pr-2 pl-4 sm:pr-4 sm:pl-6 lg:h-16">
          <Link to="/" aria-label="Ertad, home" className={`mr-auto rounded-lg py-1 ${inside ? 'lg:mr-8' : ''}`}>
            <Logo />
          </Link>
          {inside && (
            <nav aria-label="Main" className="mr-auto hidden lg:block">
              <ul className="flex gap-1">
                {main.map((x) => (
                  <li key={x.to}>
                    <NavLink to={x.to} end={x.to === '/'} className={`${wallButtonClass} aria-[current=page]:bg-wall-more`}>
                      {x.text}
                    </NavLink>
                  </li>
                ))}
              </ul>
            </nav>
          )}
          {session.user ? <Bell unread={session.unread} /> : <ButtonLink to="/sign-in" className="!border-transparent !bg-on-wall !text-wall-ink hover:!bg-on-wall-soft">Sign in</ButtonLink>}
          <Menu label="Menu" text={session.household?.name} place="top-14 right-3 lg:top-16 lg:right-[max(1rem,calc(50vw-35rem))]">
            <MenuLinks items={inside ? more(session.plusOn) : help} />
            <MenuEnd session={session} />
          </Menu>
        </div>
      </header>
      <DemoMark session={session} className="mx-auto max-w-6xl px-4 sm:px-6" />
      <Main className={`mx-auto w-full max-w-6xl flex-1 px-4 pt-5 sm:px-6 lg:pt-9 lg:pb-16 ${inside ? 'pb-28' : 'pb-12'}`}>{children}</Main>
      {inside && (
        <nav aria-label="Main" className="fixed inset-x-0 bottom-0 z-30 border-t border-line bg-surface pb-[env(safe-area-inset-bottom)] lg:hidden print:hidden">
          <ul className="mx-auto grid max-w-lg grid-cols-5">
            {main.map((x) => (
              <li key={x.to}>
                <NavLink to={x.to} end={x.to === '/'} className="group flex h-16 flex-col items-center justify-center gap-1 text-xs text-muted aria-[current=page]:font-semibold aria-[current=page]:text-accent">
                  <span className={`grid h-7 w-12 place-items-center rounded-lg transition-colors duration-150 ${x.to === '/want' ? 'bg-accent text-on-accent' : 'group-aria-[current=page]:bg-accent-soft'}`}>
                    <Icon name={x.icon} className="size-5.5" />
                  </span>
                  {x.text}
                </NavLink>
              </li>
            ))}
          </ul>
        </nav>
      )}
    </div>
  )
}

function Bell({ unread }: { unread: number }) {
  return (
    <NavLink to="/notifications" aria-label={unread > 0 ? `Notifications, ${unread} new` : 'Notifications'} className={wallButtonClass}>
      <Icon name="bell" />
      {unread > 0 && (
        <span className="absolute top-1 left-6 min-w-5 rounded-full bg-on-wall px-1 text-center text-xs leading-5 font-semibold text-wall-ink tabular-nums">{unread > 99 ? '99+' : unread}</span>
      )}
    </NavLink>
  )
}
