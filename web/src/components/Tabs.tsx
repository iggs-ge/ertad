import { NavLink } from 'react-router'

/** Tabs are links, so each has its own address and "back" works. */
export function Tabs({ label, tabs }: { label: string; tabs: { to: string; text: string; count?: number }[] }) {
  return (
    <nav aria-label={label} className="-mx-4 overflow-x-auto px-4 sm:mx-0 sm:px-0">
      <ul className="flex min-w-max gap-5 border-b border-line">
        {tabs.map((x) => (
          <li key={x.to}>
            <NavLink
              end
              to={x.to}
              className={({ isActive }) => `-mb-px inline-flex min-h-11 items-center gap-1.5 border-b-3 font-medium ${isActive ? 'border-accent' : 'border-transparent text-muted hover:text-ink'}`}
            >
              {x.text}
              {x.count !== undefined && <span className="text-sm font-normal text-muted">{x.count}</span>}
            </NavLink>
          </li>
        ))}
      </ul>
    </nav>
  )
}
