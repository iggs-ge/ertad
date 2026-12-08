import { Link } from 'react-router'
import type { DropCard } from '../../api/types'
import { amount, money } from '../../lib/format'
import { CodeChip, linkClass, rowClass } from '../ui'
import { CalendarButton } from './parts'

/**
 * One card per drop (decision 9, M-2.2, M-8.1): one supplier, day, way and window or point, one code.
 * The sentence is the server's; each order opens its own page.
 */
export function DropRow({ drop, label = 'Next delivery', link = (id) => `/orders/${id}` }: { drop: DropCard; label?: string; link?: (orderId: number) => string }) {
  return (
    <li className={`space-y-2 ${rowClass}`}>
      {/* The heading says who and when (the server's sentence); the products stand once, as the links below. */}
      <div className="flex items-start justify-between gap-4">
        <div className="min-w-0">
          <p className="text-sm text-muted">{label}</p>
          <p className="text-[17px] leading-snug font-semibold break-words">{drop.text}</p>
        </div>
        <p className="shrink-0 pt-5 text-[17px] font-semibold tabular-nums">{money(drop.total)}</p>
      </div>
      <ul aria-label={`Orders of this delivery from ${drop.supplierName}`} className="flex flex-wrap gap-x-4 gap-y-1">
        {drop.orders.map((x) => (
          <li key={x.id}>
            <Link to={link(x.id)} className={linkClass}>
              {x.product.name}, {amount(x.amount, x.product.unit)}
            </Link>
          </li>
        ))}
      </ul>
      {drop.code && <CodeChip code={drop.code} label={drop.codeFor ?? 'Your code'} />}
      <CalendarButton event={drop.calendar} kind="plain" />
    </li>
  )
}
