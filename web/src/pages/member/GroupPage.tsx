import { useEffect, useState } from 'react'
import { useLocation, useNavigate, useParams } from 'react-router'
import { useGroupPage } from '../../api/account'
import type { GroupPage as Group, Saved } from '../../api/types'
import { CategoryTile } from '../../components/drawings'
import { ComparisonText, LiveMark, Price, shopSource, Timeline, Windows } from '../../components/group'
import { JoinDialog } from '../../components/member/JoinDialog'
import { SupplierLink, wayText } from '../../components/member/parts'
import { highestPrice } from '../../components/member/SavedThings'
import { wantProduct } from '../../components/member/wantLink'
import { WishActions } from '../../components/member/WishItem'
import { CopyField } from '../../components/share'
import { Button, ButtonLink, Card, Dialog, Facts, Loaded, Notice, Page, Section, StatusText } from '../../components/ui'
import { useMe } from '../../layouts/AppShell'
import { amount, day, money, time } from '../../lib/format'

/** /g/:code, also for visitors with the link: PRODUCT.md M-5 */
export default function GroupPage() {
  const { code = '' } = useParams()
  const { user } = useMe()
  const group = useGroupPage(code)
  if (!group.data) {
    return (
      <Page title="Group">
        <Loaded query={group}>{() => null}</Loaded>
      </Page>
    )
  }
  return (
    <Page
      title={group.data.product.name}
      back={user?.role === 'member' ? { to: '/groups', label: 'Groups' } : undefined}
      lead={
        <>
          {group.data.product.accept && <p>{group.data.product.accept}</p>}
          {/* Before the end the price block says the state; a household that is in reads its own state below, one that can join reads until when (M-5.2). */}
          {!((group.data.mine !== null || group.data.canJoin) && (group.data.state === 'open' || group.data.state === 'auction')) && <p className="text-ink">{group.data.stateText}</p>}
        </>
      }
      actions={<Share group={group.data} />}
    >
      <Loaded query={group}>{(data) => <GroupContent group={data} />}</Loaded>
    </Page>
  )
}

function Share({ group }: { group: Group }) {
  const [open, setOpen] = useState(false)
  const link = window.location.origin + group.sharePath
  return (
    <>
      <Button icon="share" onClick={() => setOpen(true)}>
        Share
      </Button>
      {open && (
        <Dialog title={`Share the group for ${group.product.name}`} onClose={() => setOpen(false)}>
          <div className="space-y-5">
            <p>Who opens the link sees the group, but no names. In this version the link works only on this PC.</p>
            <CopyField label="Link" value={link} />
          </div>
        </Dialog>
      )}
    </>
  )
}

function GroupContent({ group }: { group: Group }) {
  const { product, comparison, shopPrice } = group
  const { unit } = product
  const location = useLocation()
  const navigate = useNavigate()
  // Joined a moment ago, here or on the list of groups. Shown once, not at each visit.
  const [joined, setJoined] = useState<Saved | null>((location.state as { saved?: Saved } | null)?.saved ?? null)
  // ?join=1: the person pressed "Join" as a visitor and has signed in since. The form stays open when the group closes meanwhile, and says so.
  const [joining, setJoining] = useState(new URLSearchParams(location.search).has('join') && group.canJoin && group.viewer === 'ownArea')
  useEffect(() => {
    if (location.state || location.search) void navigate(location.pathname, { replace: true, state: null })
  }, [location, navigate])

  return (
    <div className="grid gap-x-12 gap-y-8 lg:grid-cols-[minmax(0,3fr)_minmax(0,2fr)]">
      <div className="space-y-8 lg:space-y-10">
        <Card className="overflow-hidden">
          <div className="space-y-3 p-4 sm:p-6">
            <div className="flex items-start justify-between gap-4">
              <div className="min-w-0 space-y-2">
                <GroupPrice group={group} />
              </div>
              <CategoryTile category={product.category} className="size-16 shrink-0 sm:size-20" />
            </div>
            <div className="space-y-4 border-t border-line pt-4">
              {joined && (
                <div role="status">
                  <Notice tone="good" title="You are in the group">
                    {joined.note}
                  </Notice>
                </div>
              )}
              <Own group={group} onJoin={() => setJoining(true)} />
            </div>
          </div>
          <Windows households={group.households} mine={group.mine !== null} justJoined={joined !== null}>
            <span className="text-on-wall-soft">{amount(group.quantity, unit)} together</span>
          </Windows>
        </Card>
        {group.viewer === 'visitor' && (
          <Section title="How it works">
            <p className="max-w-[65ch]">
              You say how much you want, and that does not bind you. Suppliers compete in a live auction for the order of all households together; the lowest price wins. Then you see the final price and pay
              online, or say no. The price you see is all you pay. The money is held when you say yes and taken only when we order. The supplier brings it to your door or to its pickup point.
            </p>
          </Section>
        )}
      </div>
      <div className="space-y-8 lg:space-y-10">
        <Section title="Compared with the shop">
          {comparison ? (
            <Facts
              items={[
                { label: 'Shop price', value: `${money(comparison.price)} per ${unit}` },
                { label: 'Seen', value: shopSource(comparison) },
                // Nothing is saved before the order is paid out (P-17), so this says less or more, never "saved"; live, at the price of now.
                {
                  label: `${comparison.difference < 0 ? 'More than the shop' : 'Below the shop'}${group.price.kind === 'live' ? ' at the live price' : ''}`,
                  value: `${money(Math.abs(comparison.difference))} per ${unit}`,
                },
                ...(comparison.forAmount !== null && group.mine !== null
                  ? [{ label: `For your ${amount(group.mine, unit)}`, value: `${money(Math.abs(comparison.forAmount))} ${comparison.forAmount < 0 ? 'more' : 'less'}` }]
                  : []),
              ]}
            />
          ) : shopPrice ? (
            <Facts
              items={[
                { label: 'Shop price', value: `${money(shopPrice.price)} per ${unit}` },
                { label: 'Seen', value: shopSource(shopPrice) },
              ]}
            />
          ) : (
            <p className="text-muted">No recent shop price to compare with.</p>
          )}
        </Section>
        <Section title="Delivery">
          {group.winner ? (
            <div className="space-y-2">
              <p>
                <SupplierLink supplier={group.winner.supplier} /> delivers on {day(group.winner.deliveryDay)}.
              </p>
              <ul className="list-disc space-y-1 pl-5">
                {group.winner.ways.map((x) => (
                  <li key={x}>{wayText(x, group.winner!.window, group.winner!.point)}</li>
                ))}
              </ul>
            </div>
          ) : (
            <p>{group.deliveryText}</p>
          )}
        </Section>
        {group.state !== 'stopped' && (
          <Section title="What happens when">
            <Timeline steps={group.timeline} beforeEnd={group.state === 'open' || group.state === 'auction'} />
          </Section>
        )}
      </div>
      {joining && (
        <JoinDialog
          code={group.code}
          name={product.name}
          onClose={() => setJoining(false)}
          onJoined={(saved) => {
            setJoined(saved)
            setJoining(false)
          }}
        />
      )}
    </div>
  )
}

/** M-5.2: before the auction, live, and after. The supplier name is never shown before the end. */
function GroupPrice({ group }: { group: Group }) {
  const { price, product, shopPrice, comparison } = group
  const { unit } = product
  if (price.kind === 'none') {
    return (
      <>
        <p className="text-[1.75rem] leading-tight font-semibold">{group.state === 'stopped' ? 'No price' : 'No price yet'}</p>
        {group.waitingFor ? <p>{price.text}</p> : group.state !== 'stopped' && <p>Suppliers bid from {time(price.opensAt)}.</p>}
        {group.waitingFor === 'noPriceLimit' && group.myWishes.some((x) => x.can.limits) && <p className="text-[15px]">Give your highest price with “Change” below.</p>}
        <p className="text-[15px] text-muted">{shopPrice ? `Shop price ${money(shopPrice.price)} per ${unit}` : 'No recent shop price to compare with'}</p>
      </>
    )
  }
  if (price.kind === 'live') {
    return (
      <>
        <LiveMark />
        {price.price === null ? <p className="text-[1.75rem] leading-tight font-semibold">Waiting for the first bid</p> : <Price price={price.price} unit={unit} size="large" />}
        <p className="text-[15px]">
          {price.bids === 1 ? '1 bid' : `${price.bids} bids`}. Never above {money(price.ceiling)} per {unit}.
        </p>
        {price.price !== null && (
          <p>
            <ComparisonText comparison={comparison} />
          </p>
        )}
        {price.next && (
          <p className="text-[15px]">
            From {amount(price.next.from, unit)}: <strong className="font-semibold">{money(price.next.price)}</strong> ({amount(price.next.missing, unit)} more needed)
          </p>
        )}
        {group.endsAt && <p className="text-[15px] text-muted">The auction ends {time(group.endsAt)}, a little later if bids come at the end.</p>}
      </>
    )
  }
  return (
    <>
      <p className="text-sm font-medium text-muted">Final price</p>
      <Price price={price.price} unit={unit} size="large" />
      <p>
        <ComparisonText comparison={comparison} />
      </p>
    </>
  )
}

/** The own amount, bound or not, and the one main button. */
function Own({ group, onJoin }: { group: Group; onJoin: () => void }) {
  const { household, user } = useMe()
  const { product, myWishes, viewer, canJoin } = group
  if (viewer === 'admin' || viewer === 'supplier') {
    return (
      <p className="text-muted">
        {user?.name}, this is what members and visitors see.
      </p>
    )
  }
  if (viewer === 'otherArea') {
    return (
      <div className="space-y-3">
        <p>{group.otherAreaText}</p>
        <ButtonLink kind="primary" to={wantProduct(product)} className="max-sm:w-full">
          Wish for this in my area
        </ButtonLink>
      </div>
    )
  }
  const oneTime = myWishes.some((x) => x.subscription === null)
  if (myWishes.length > 0) {
    return (
      <div className="space-y-5">
        {myWishes.map((x, i) => (
          <div key={x.id} className="space-y-1.5">
            <p className="text-lg font-semibold">
              You want {x.amount !== null && amount(x.amount, product.unit)}
              {x.subscription && ` for ${x.subscription.name}`}
            </p>
            {highestPrice(x) && <p className="text-[15px] text-muted">{highestPrice(x)}</p>}
            <StatusText status={x.status} />
            <WishActions wish={x} main={i === 0} />
          </div>
        ))}
        {canJoin && !oneTime && <Button onClick={onJoin}>Add some, one time</Button>}
      </div>
    )
  }
  if (!canJoin) {
    return (
      <ButtonLink kind="primary" to={household ? wantProduct(product) : `/start?to=${encodeURIComponent(wantProduct(product))}`} className="max-sm:w-full">
        Wish for this
      </ButtonLink>
    )
  }
  const back = encodeURIComponent(`/g/${group.code}?join=1`)
  return (
    <div className="space-y-3">
      <p>
        {group.mine === null && `You can join until ${time(group.closesAt)}. `}Joining does not bind you.
      </p>
      {household ? (
        <Button kind="primary" onClick={onJoin} className="w-full sm:w-auto">
          Join
        </Button>
      ) : (
        <div className="flex flex-wrap gap-2">
          <ButtonLink kind="primary" to={`/start?to=${back}`} className="max-sm:w-full">
            Join
          </ButtonLink>
          {!user && (
            <ButtonLink to={`/sign-in?to=${back}`} className="max-sm:w-full">
              I have an account
            </ButtonLink>
          )}
        </div>
      )}
    </div>
  )
}
