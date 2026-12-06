import type { Wish } from '../../api/types'
import { RowList, rowClass, StatusText } from '../ui'
import { WishItem } from './WishItem'

/** A sentence that several wishes share stands once, above them (G-3). */
export function WishGroups({ wishes, inSubscription = false }: { wishes: Wish[]; inSubscription?: boolean }) {
  const same = groupBy(wishes, (x) => x.status.text).map(([, list]) => list)
  const alone = same.filter((x) => x.length === 1).flat()
  return (
    <div className="space-y-4">
      {same
        .filter((x) => x.length > 1)
        .map((list) => (
          <RowList key={list[0].id}>
            <li className={`rounded-t-xl bg-well ${rowClass}`}>
              <p className="mb-1 font-semibold">For these {list.length}</p>
              <StatusText status={list[0].status} />
            </li>
            {list.map((x) => (
              <li key={x.id} className={rowClass}>
                <WishItem wish={x} inSubscription={inSubscription} saidAbove />
              </li>
            ))}
          </RowList>
        ))}
      {alone.length > 0 && (
        <RowList>
          {alone.map((x) => (
            <li key={x.id} className={rowClass}>
              <WishItem wish={x} inSubscription={inSubscription} />
            </li>
          ))}
        </RowList>
      )}
    </div>
  )
}

/** In the order of the server. */
export function groupBy(wishes: Wish[], key: (wish: Wish) => string): [string, Wish[]][] {
  const groups = new Map<string, Wish[]>()
  for (const x of wishes) groups.set(key(x), [...(groups.get(key(x)) ?? []), x])
  return [...groups]
}
