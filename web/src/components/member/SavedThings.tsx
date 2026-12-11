import type { Saved, Wish } from '../../api/types'
import { amount, day, money, unitName } from '../../lib/format'
import { ProductTile } from '../drawings'
import { ButtonLink, linkClass, RowList, rowClass, StatusText } from '../ui'
import { Link } from 'react-router'

export const wishName = (wish: Wish) => wish.product?.name ?? wish.freeText ?? ''
export const wishAmount = (wish: Wish) => (wish.product && wish.amount !== null ? amount(wish.amount, wish.product.unit) : wish.freeAmount)
/** The number that decides whether a wish is bound ("we say yes for you at your highest price or less"), so it stands with every wish. */
export const highestPrice = (wish: Wish) =>
  wish.product && wish.maxPrice !== null ? `Your highest price ${money(wish.maxPrice)} per ${unitName(1, wish.product.unit)}${wish.autoBuy ? ', automatic' : ''}` : null

/** After saving (M-3.7): for each thing its group and day, when to come back, and what happens without an answer (the status of the wish). */
export function SavedThings({ saved }: { saved: Saved }) {
  return (
    <div className="space-y-4">
      <RowList>
        {saved.things.map((x, i) => (
          <li key={i} className={`space-y-2 ${rowClass}`}>
            <div className="flex items-start gap-3">
              {x.wish?.product && <ProductTile product={x.wish.product} className="size-11" />}
              <div className="min-w-0 flex-1">
                {x.wish && (
                  <p className="text-lg leading-snug font-semibold wrap-anywhere">
                    {wishName(x.wish)}
                    {wishAmount(x.wish) && `, ${wishAmount(x.wish)}`}
                  </p>
                )}
                <p className="text-[15px]">
                  {x.wish === null && x.text}
                  {x.wish?.group && (
                    <Link to={`/g/${x.wish.group.code}`} className={`inline-flex min-h-11 items-center ${linkClass}`}>
                      See the group for {day(x.wish.group.day)}
                    </Link>
                  )}
                </p>
                {x.wish && highestPrice(x.wish) && <p className="text-[15px] text-muted">{highestPrice(x.wish)}</p>}
                {x.subscriptionId !== null && (
                  <p className="text-[15px]">
                    <Link to={`/subscriptions/${x.subscriptionId}`} className={`inline-flex min-h-11 items-center ${linkClass}`}>
                      Open {x.addedTo ?? 'the subscription'}
                    </Link>
                  </p>
                )}
              </div>
            </div>
            {x.wish && <StatusText status={x.wish.status} />}
          </li>
        ))}
      </RowList>
      <p className="text-muted">{saved.note}</p>
      <div className="flex flex-wrap gap-2">
        <ButtonLink kind="primary" to="/list">
          Go to my list
        </ButtonLink>
      </div>
    </div>
  )
}
