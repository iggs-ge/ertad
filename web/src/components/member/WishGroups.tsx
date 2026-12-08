import type { Wish } from '../../api/types'
import { RowList, rowClass, StatusText } from '../ui'
import { WishItem } from './WishItem'

/**
 * A sentence that several wishes share stands once, above them (G-3). Not only a whole status that is the same: when the
 * server's sentences end the same way ("… You can change to no until today, Fri 18 Dec, 20:00; the hold is then let go."),
 * that end stands once above them and each wish keeps only what is its own ("We said yes for you at 1.33 ₾ …").
 * `pay`: the block has its own "Pay or say no", so a wish does not repeat it.
 */
export function WishGroups({ wishes, inSubscription = false, pay = true }: { wishes: Wish[]; inSubscription?: boolean; pay?: boolean }) {
  const groups = shared(wishes)
  const alone = groups.filter((x) => x.wishes.length === 1).flatMap((x) => x.wishes)
  return (
    <div className="space-y-4">
      {groups
        .filter((x) => x.wishes.length > 1)
        .map(({ wishes: list, above, own }) => (
          <RowList key={list[0].id}>
            <li className={`rounded-t-xl bg-well ${rowClass}`}>
              <p className="mb-1 font-semibold">For these {list.length}</p>
              <StatusText status={{ ...list[0].status, text: above }} />
            </li>
            {list.map((x) => (
              <li key={x.id} className={rowClass}>
                <WishItem wish={x} inSubscription={inSubscription} own={own(x)} pay={pay} />
              </li>
            ))}
          </RowList>
        ))}
      {alone.length > 0 && (
        <RowList>
          {alone.map((x) => (
            <li key={x.id} className={rowClass}>
              <WishItem wish={x} inSubscription={inSubscription} pay={pay} />
            </li>
          ))}
        </RowList>
      )}
    </div>
  )
}

/** The server's sentences of a status. A full stop inside an amount ("2.84") or a time is not followed by a space and a capital or digit. */
export const sentences = (text: string) => text.split(/(?<=\.)\s+(?=[A-Z0-9])/)

/**
 * Wishes in the order of the server, bucketed by the last sentence of their status (and its tone). In a bucket of several, the
 * sentences at the end that all share stand above; `own` is what is left of each (empty: the whole status is said above).
 */
function shared(wishes: Wish[]) {
  const buckets = groupBy(wishes, (x) => `${x.status.tone}|${sentences(x.status.text).at(-1)}`).map(([, list]) => list)
  return buckets.map((list) => {
    const all = list.map((x) => sentences(x.status.text))
    let n = 1
    while (all.every((s) => s.length > n && s.at(-1 - n) === all[0].at(-1 - n))) n++
    const above = all[0].slice(-n).join(' ')
    return {
      wishes: list,
      above,
      own: (x: Wish) => sentences(x.status.text).slice(0, -n).join(' '),
    }
  })
}

/** In the order of the server. */
export function groupBy(wishes: Wish[], key: (wish: Wish) => string): [string, Wish[]][] {
  const groups = new Map<string, Wish[]>()
  for (const x of wishes) groups.set(key(x), [...(groups.get(key(x)) ?? []), x])
  return [...groups]
}
