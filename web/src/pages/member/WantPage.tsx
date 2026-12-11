import { useEffect, useState } from 'react'
import { Link, useSearchParams } from 'react-router'
import { useProductSearch } from '../../api/account'
import { useOrderAgain, useParseList } from '../../api/member'
import type { ProductHit, Saved } from '../../api/types'
import { ProductTile } from '../../components/drawings'
import { TextArea } from '../../components/forms'
import { CheckList } from '../../components/member/CheckList'
import { draftOfProduct, draftOfRow, forgetList, keptList, type Draft } from '../../components/member/drafts'
import { SavedThings } from '../../components/member/SavedThings'
import { useDebounced } from '../../components/member/useDebounced'
import { Icon } from '../../components/icons'
import { Actions, Button, EmptyState, linkClass, Loaded, Page, ProductSeason, RowList, Skeleton } from '../../components/ui'
import { useMe } from '../../layouts/AppShell'
import { amount, day, money, unitName } from '../../lib/format'

/** /want, also "Wish again", "Wish for this" and "Order again" with the values filled in: PRODUCT.md M-3 */
export default function WantPage() {
  const [params, setParams] = useSearchParams()
  const [saved, setSaved] = useState<Saved | null>(null)
  const restart = () => {
    setSaved(null)
    setParams({}, { replace: true })
  }
  if (saved) {
    return (
      <Page title="Saved" lead="This is what happens now." narrow actions={<Button onClick={restart}>Add more</Button>}>
        <SavedThings saved={saved} />
      </Page>
    )
  }
  const order = Number(params.get('order'))
  const product = Number(params.get('product'))
  if (order) return <Again orderId={order} onSaved={setSaved} />
  if (params.has('restore')) return <Restored onSaved={setSaved} onBack={restart} />
  // A new product in the address is a new form.
  if (product) return <OneProduct key={params.toString()} id={product} params={params} onSaved={setSaved} onBack={restart} />
  return <Write key={params.toString()} start={params.get('text') ?? ''} onSaved={setSaved} />
}

function Write({ start, onSaved }: { start: string; onSaved: (saved: Saved) => void }) {
  const [text, setText] = useState(start)
  const [drafts, setDrafts] = useState<Draft[] | null>(null)
  const parse = useParseList()
  const settled = useDebounced(text.trim())
  // One thing is searched while it is typed. Several things are a list.
  const several = /[\n,;]/.test(settled)
  const search = useProductSearch({ q: several ? '' : settled, limit: 8 })

  if (drafts) {
    return (
      <Page title={drafts.length === 1 ? 'Check your wish' : 'Check your list'} narrow>
        <CheckList start={drafts} onSaved={onSaved} onBack={() => setDrafts(null)} />
      </Page>
    )
  }
  const hits = settled && !several ? search.data : undefined
  return (
    <Page title="What does your home need?" narrow>
      <form
        onSubmit={(e) => {
          e.preventDefault()
          if (text.trim())
            parse.mutate(text, {
              onSuccess: (rows) => setDrafts(rows.map(draftOfRow)),
            })
        }}
      >
        <TextArea
          label="One thing, or your whole list"
          rows={3}
          maxLength={4000}
          value={text}
          onChange={setText}
          placeholder="milk 4 l weekly, 2 kg rice, washing powder monthly max 25"
          hint="Write it as you like, in English or Georgian. Separate things with commas or new lines."
        />
        <Actions error={parse.error}>
          <Button type="submit" kind="primary" disabled={!text.trim()} busy={parse.isPending}>
            {several ? 'Check my list' : 'Check it'}
          </Button>
        </Actions>
      </form>
      {!settled && (
        <p>
          Things a home needs again and again are also in our{' '}
          <Link to="/list/subscriptions" className={linkClass}>
            baskets
          </Link>
          .
        </p>
      )}
      {settled && !several && (
        <div aria-live="polite" className="space-y-3">
          {search.isPending && <Skeleton rows={1} />}
          {hits?.length === 0 && (
            <p className="text-muted">
              Nothing in the catalogue has the name “{settled}”. Press “Check it”: we read amounts too, and can look for things we do not have yet.
            </p>
          )}
          {hits && hits.length > 0 && (
            <>
              <h2 className="text-xl font-semibold">{hits.length === 1 ? '1 product fits' : `${hits.length} products fit`}</h2>
              <RowList>
                {hits.map((x) => (
                  <li key={x.product.id}>
                    <Hit hit={x} onPick={() => setDrafts([draftOfProduct(x)])} />
                  </li>
                ))}
              </RowList>
            </>
          )}
        </div>
      )}
    </Page>
  )
}

/** Unit, shop price if recent, and the open group in the area if there is one (M-3.1). */
function Hit({ hit: { product, shopPrice, group }, onPick }: { hit: ProductHit; onPick: () => void }) {
  const { today } = useMe()
  return (
    <button
      type="button"
      onClick={onPick}
      className="flex w-full items-center gap-3 rounded-xl px-4 py-3 text-left transition-colors duration-150 hover:bg-well/60 sm:px-5"
    >
      <ProductTile product={product} className="size-11" />
      <span className="min-w-0 flex-1">
        <span className="block text-lg leading-snug font-semibold wrap-anywhere">{product.name}</span>
        <span className="block text-[15px] text-muted">
          From {amount(product.smallest, product.unit)}. {shopPrice ? `Normal shop price ${money(shopPrice.price)} per ${unitName(1, product.unit)}.` : 'No recent shop price.'}
        </span>
        {group && <span className="block text-[15px] text-good">Group open for {day(group.day)}</span>}
        <span className="mt-1 block empty:hidden">
          <ProductSeason product={product} today={today} />
        </span>
      </span>
      <Icon name="next" className="size-4 text-muted" />
    </button>
  )
}

function OneProduct({ id, params, onSaved, onBack }: { id: number; params: URLSearchParams; onSaved: (saved: Saved) => void; onBack: () => void }) {
  const search = useProductSearch({ q: params.get('name') ?? '', limit: 20 })
  return (
    <Page title="Check your wish" narrow>
      <Loaded query={search} rows={1}>
        {(hits) => {
          const hit = hits.find((x) => x.product.id === id)
          if (!hit) {
            return (
              <EmptyState
                title="This product is not in the catalogue any more"
                action={
                  <Button kind="primary" onClick={onBack}>
                    Say what you want
                  </Button>
                }
              >
                Write it in your own words, and we look for it.
              </EmptyState>
            )
          }
          const wanted = Number(params.get('amount'))
          const draft = draftOfProduct(hit, {
            ...(wanted > 0 ? { amount: wanted } : {}),
            maxPrice: Number(params.get('max')) || null,
          })
          return <CheckList start={[draft]} onSaved={onSaved} onBack={onBack} />
        }}
      </Loaded>
    </Page>
  )
}

function Again({ orderId, onSaved }: { orderId: number; onSaved: (saved: Saved) => void }) {
  const rows = useOrderAgain(orderId)
  return (
    <Page title="Order again" lead="The same amounts as one-time wishes. Change what you like." back={{ to: `/orders/${orderId}`, label: 'Order' }} narrow>
      <Loaded query={rows}>
        {(list) =>
          list.length > 0 ? (
            <CheckList start={list.map(draftOfRow)} onSaved={onSaved} />
          ) : (
            <p>
              None of these products is in the catalogue any more.{' '}
              <Link to="/want" className={linkClass}>
                Say what you want
              </Link>
            </p>
          )
        }
      </Loaded>
    </Page>
  )
}

/** The list and ticks kept while the test card was saved (TECHNICAL.md 14.1). Read once: a reload starts with an empty form. */
function Restored({ onSaved, onBack }: { onSaved: (saved: Saved) => void; onBack: () => void }) {
  const [kept] = useState(keptList)
  useEffect(forgetList, [])
  if (!kept) return <Write start="" onSaved={onSaved} />
  return (
    <Page title={kept.drafts.length === 1 ? 'Check your wish' : 'Check your list'} narrow>
      <CheckList start={kept.drafts} startDelivery={kept.delivery} onSaved={onSaved} onBack={onBack} />
    </Page>
  )
}
