import type { Basket } from '../../api/types'
import { money } from '../../lib/format'
import { howOftenName } from '../../lib/labels'
import { LinkRow, RowList, Tag } from '../ui'

/** Baskets to choose from (M-7.3). The suggested ones come first. */
export function BasketRows({ baskets, next }: { baskets: Basket[]; next?: string }) {
  return (
    <RowList>
      {baskets
        .toSorted((a, b) => Number(b.suggested) - Number(a.suggested))
        .map((x) => (
          <LinkRow key={x.id} to={`/baskets/${x.id}${next ?? ''}`}>
            <span className="flex flex-wrap items-center gap-x-3 gap-y-1">
              <span className="text-lg font-semibold">{x.name}</span>
              {x.suggested && <Tag tone="good">Fits your home</Tag>}
            </span>
            <span className="block">
              {howOftenName[x.rhythm]}, {x.forText}. {x.items.map((i) => i.product.name).join(', ')}.
            </span>
            <span className="block text-[15px] text-muted">{aboutText(x)}</span>
          </LinkRow>
        ))}
    </RowList>
  )
}

export function aboutText({ about, withoutPrice, items }: Pick<Basket, 'about' | 'withoutPrice'> & { items: unknown[] }) {
  if (withoutPrice >= items.length) return 'No recent shop prices to compare with.'
  const missing = withoutPrice === 0 ? '' : withoutPrice === 1 ? ' 1 product without a recent shop price is not in it.' : ` ${withoutPrice} products without a recent shop price are not in it.`
  return `About ${money(about)} at normal shop prices.${missing}`
}
