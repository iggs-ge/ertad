import { useEffect, useId, useRef, type ReactNode } from 'react'
import { Link, NavLink, useLocation } from 'react-router'
import { useSignOut } from '../api/account'
import { useMoveClock } from '../api/admin'
import type { Session } from '../api/types'
import { Icon, Logo, type IconName } from '../components/icons'
import { useToast } from '../components/toast'
import { errorText } from '../components/ui'
import { time } from '../lib/format'
import { useTheme, type Theme } from '../lib/theme'

/** The page itself. Keyboard and screen reader users start at the new page, not at the old link. */
export function Main({ className, children }: { className: string; children: ReactNode }) {
  const { pathname } = useLocation()
  const main = useRef<HTMLElement>(null)
  const previous = useRef(pathname)
  useEffect(() => {
    if (previous.current === pathname) return
    previous.current = pathname
    window.scrollTo(0, 0)
    main.current?.focus({ preventScroll: true })
  }, [pathname])
  return (
    <main id="main" ref={main} tabIndex={-1} className={className}>
      {children}
    </main>
  )
}

export const SkipLink = () => (
  <a href="#main" className="sr-only rounded-lg bg-accent px-4 py-2 text-on-accent focus:not-sr-only focus:fixed focus:top-3 focus:left-3 focus:z-50">
    Skip to the page
  </a>
)

export interface NavItem {
  to: string
  text: string
  icon: IconName
}

export const wallButtonClass = 'relative inline-flex min-h-11 items-center gap-2 rounded-lg px-3 font-medium text-on-wall transition-colors duration-150 hover:bg-wall-more'

/** Opens from a button in the header and closes by itself after a choice, a tap beside it or Escape. */
export function Menu({
  label,
  icon = 'menu',
  text,
  place,
  className = '',
  children,
}: {
  label: string
  icon?: IconName
  text?: string
  /** Where the list stands: distances from the edges of the window. */
  place: string
  className?: string
  children: ReactNode
}) {
  const id = useId()
  const menu = useRef<HTMLDivElement>(null)
  return (
    <div className={className}>
      <button type="button" popoverTarget={id} aria-label={label} className={wallButtonClass}>
        <Icon name={icon} />
        {text && <span className="max-w-40 truncate max-lg:hidden">{text}</span>}
      </button>
      {/* The keyboard activates the links themselves; this only closes the menu behind them. */}
      {/* eslint-disable-next-line jsx-a11y/click-events-have-key-events, jsx-a11y/no-static-element-interactions */}
      <div
        id={id}
        ref={menu}
        popover="auto"
        onClick={(e) => (e.target as Element).closest('a, [data-close]') && menu.current?.hidePopover()}
        className={`inset-auto m-0 max-h-[calc(100dvh-5rem)] w-72 max-w-[calc(100vw-1.5rem)] overflow-y-auto overscroll-contain rounded-xl border border-line bg-float p-2 text-ink shadow-float open:animate-appear ${place}`}
      >
        {children}
      </div>
    </div>
  )
}

export const menuItemClass = 'flex min-h-11 w-full items-center gap-3 rounded-lg px-3 text-left hover:bg-well aria-[current=page]:bg-accent-soft aria-[current=page]:font-medium'

export function MenuLinks({ items }: { items: NavItem[] }) {
  return (
    <ul>
      {items.map((x) => (
        <li key={x.to}>
          <NavLink to={x.to} end={x.to === '/admin' || x.to === '/supplier'} className={menuItemClass}>
            <Icon name={x.icon} className="size-5 text-muted" />
            {x.text}
          </NavLink>
        </li>
      ))}
    </ul>
  )
}

/** The bell with the number of new notifications. Members and suppliers. */
export function Bell({ unread }: { unread: number }) {
  return (
    <NavLink to="/notifications" aria-label={unread > 0 ? `Notifications, ${unread} new` : 'Notifications'} className={wallButtonClass}>
      <Icon name="bell" />
      {unread > 0 && (
        <span className="absolute top-0.5 left-5.5 min-w-6 rounded-full whitespace-nowrap bg-on-wall px-1.5 text-center text-sm leading-6 font-semibold text-wall-ink tabular-nums">{unread > 99 ? '99+' : unread}</span>
      )}
    </NavLink>
  )
}

/** The end of each menu: light or dark, and sign out. */
export function MenuEnd({ session }: { session: Session }) {
  const signOut = useSignOut()
  const toast = useToast()
  return (
    <div className="mt-2 border-t border-line pt-2 first:mt-0 first:border-0 first:pt-0">
      <ThemeChoice />
      {session.user && (
        <button type="button" data-close disabled={signOut.isPending} onClick={() => signOut.mutate(undefined, { onError: (error) => toast({ text: errorText(error) }) })} className={menuItemClass}>
          <Icon name="signOut" className="size-5 text-muted" />
          Sign out {session.user.name}
        </button>
      )}
    </div>
  )
}

export function ThemeChoice() {
  const { theme, setTheme } = useTheme()
  const id = useId()
  return (
    <div className="flex min-h-11 items-center gap-3 px-3">
      <Icon name="theme" className="size-5 text-muted" />
      <label htmlFor={id}>Colours</label>
      <select id={id} value={theme} onChange={(e) => setTheme(e.target.value as Theme)} className="ml-auto min-h-11 rounded-lg border border-edge bg-surface px-2 text-ink">
        <option value="system">As this device</option>
        <option value="light">Light</option>
        <option value="dark">Dark</option>
      </select>
    </div>
  )
}

/** On every page while demo data is on (G-10). The admin moves the clock here (D-2). */
export function DemoMark({ session, className }: { session: Session; className: string }) {
  if (!session.demo) return null
  return (
    <aside aria-label="Demo" className="border-b border-line bg-well py-2 text-sm text-muted print:hidden">
      <div className={`flex flex-wrap items-center gap-x-5 gap-y-1 ${className}`}>
        <span>Demo data: people, suppliers and prices are made up</span>
        {session.user?.role === 'admin' && <DemoClock now={session.now} />}
      </div>
    </aside>
  )
}

function DemoClock({ now }: { now: string }) {
  const move = useMoveClock()
  const toast = useToast()
  const jumps = [
    ['hour', 'One hour on'],
    ['day', 'One day on'],
    ['nextEvent', 'To the next event'],
  ] as const
  return (
    <span className="flex flex-wrap items-center gap-x-4 lg:ml-auto">
      <span className="inline-flex items-center gap-1.5 font-medium text-ink">
        <Icon name="clock" className="size-4" />
        {time(now)}
      </span>
      {jumps.map(([to, text]) => (
        <button
          key={to}
          type="button"
          disabled={move.isPending}
          onClick={() => move.mutate(to, { onSuccess: (answer) => toast({ text: answer.text }), onError: (error) => toast({ text: errorText(error) }) })}
          className="min-h-11 font-medium text-accent underline underline-offset-4 disabled:opacity-50"
        >
          {text}
        </button>
      ))}
    </span>
  )
}

/**
 * The frame of members, visitors and payers. Phone: header with bell and menu, the places at the bottom (labels 14 px). Desk: the places in the
 * header. `places` null: a visitor, no places. `highlight`: the place drawn as the main one ("I want").
 */
export function PlacesFrame({
  session,
  places,
  menu,
  menuText,
  highlight,
  children,
}: {
  session: Session
  places: NavItem[] | null
  menu: NavItem[]
  menuText?: string
  highlight?: string
  children: ReactNode
}) {
  const home = places?.[0]?.to ?? '/'
  return (
    <div className="flex min-h-dvh flex-col">
      <SkipLink />
      <header className="sticky top-0 z-30 bg-wall text-on-wall print:hidden">
        <div className="mx-auto flex h-14 max-w-6xl items-center gap-1 pr-2 pl-4 sm:pr-4 sm:pl-6 lg:h-16">
          <Link to={home} aria-label="Ertad, home" className={`mr-auto inline-flex min-h-11 items-center rounded-lg ${places ? 'lg:mr-8' : ''}`}>
            <Logo />
          </Link>
          {places && (
            <nav aria-label="Main" className="mr-auto hidden lg:block">
              <ul className="flex gap-1">
                {places.map((x) => (
                  <li key={x.text}>
                    <NavLink to={x.to} end={x.to === home} className={`${wallButtonClass} aria-[current=page]:bg-wall-more`}>
                      {x.text}
                    </NavLink>
                  </li>
                ))}
              </ul>
            </nav>
          )}
          {session.user ? (
            <Bell unread={session.unread} />
          ) : (
            <Link to="/sign-in" className="inline-flex min-h-11 items-center rounded-lg bg-on-wall px-4 font-medium text-wall-ink hover:bg-on-wall-soft">
              Sign in
            </Link>
          )}
          <Menu label="Menu" text={menuText} place="top-14 right-3 lg:top-16 lg:right-[max(1rem,calc(50vw-35rem))]">
            <MenuLinks items={menu} />
            <MenuEnd session={session} />
          </Menu>
        </div>
      </header>
      <DemoMark session={session} className="mx-auto max-w-6xl px-4 sm:px-6" />
      <Main className={`mx-auto w-full max-w-6xl flex-1 px-4 pt-5 sm:px-6 lg:pt-9 lg:pb-16 ${places ? 'pb-28' : 'pb-12'}`}>{children}</Main>
      {places && (
        <nav aria-label="Main" className="fixed inset-x-0 bottom-0 z-30 border-t border-line bg-surface pb-[env(safe-area-inset-bottom)] lg:hidden print:hidden">
          <ul className="mx-auto grid max-w-lg" style={{ gridTemplateColumns: `repeat(${places.length}, minmax(0, 1fr))` }}>
            {places.map((x) => (
              <li key={x.text}>
                <NavLink
                  to={x.to}
                  end={x.to === home}
                  className="group flex h-16 flex-col items-center justify-center gap-0.5 text-sm text-muted aria-[current=page]:font-semibold aria-[current=page]:text-accent"
                >
                  <span className={`grid h-7 w-12 place-items-center rounded-lg transition-colors duration-150 ${x.to === highlight ? 'bg-accent text-on-accent' : 'group-aria-[current=page]:bg-accent-soft'}`}>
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
