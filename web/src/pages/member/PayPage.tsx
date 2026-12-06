import { useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router'
import { useChooseWay, useHousehold, useLowerAmount, usePay, useSayNo, useStartPay } from '../../api/member'
import type { PayItem, PayPage as Pay, Way } from '../../api/types'
import { CategoryTile } from '../../components/drawings'
import { AmountField, Checkbox, fieldError, Segmented } from '../../components/forms'
import { ComparisonText } from '../../components/group'
import { SupplierLink, TestPaymentMark, wayText } from '../../components/member/parts'
import { ActionError, Actions, Button, ButtonLink, Card, Dialog, Due, EmptyState, linkClass, Loaded, Notice, Page, StatusText } from '../../components/ui'
import { amount, day, money, time } from '../../lib/format'
import { wayName } from '../../lib/labels'

/** /pay: every price to pay or say no to, PRODUCT.md M-6 */
export default function PayPage() {
  const [params] = useSearchParams()
  const pay = usePay(params.get('checkout'))
  return (
    <Page title="Pay or say no" narrow back={{ to: '/', label: 'Home' }}>
      <TestPaymentMark />
      <Loaded query={pay}>{(data) => <Content page={data} />}</Loaded>
    </Page>
  )
}

/** The way of each item to pay: the server's choice, or the one the person picked here. */
type Ways = Record<number, Way | null>

function Content({ page }: { page: Pay }) {
  const navigate = useNavigate()
  const start = useStartPay()
  const [ways, setWays] = useState<Ways>({})
  // Only what still waits for an answer: an item said No keeps its own Pay to change the answer (G-5), but the header does not push it again.
  const toPay = page.items.filter((x) => x.canPay && x.answer === 'asked')
  const wayOf = (x: PayItem) => ways[x.wishId] ?? x.way ?? (x.ways.length === 1 ? x.ways[0] : null)
  // M-6.6: the way picked here counts too, so the address is asked for before Pay and not after a refusal.
  const household = useHousehold().data
  const noAddress = household ? household.address === null || household.phone === null : page.needsAddress
  const needsAddress = (x: PayItem) => noAddress && (x.canPay || x.answer === 'yes') && wayOf(x) === 'door'
  const blocked = (x: PayItem) => wayOf(x) === null || needsAddress(x)

  function pay(items: PayItem[]) {
    const chosen = items.map((x) => ({ wishId: x.wishId, price: x.price, amount: x.amount, way: wayOf(x) }))
    if (items.some(blocked)) return
    start.mutate({ items: chosen.map((x) => ({ ...x, way: x.way as Way })) }, { onSuccess: (x) => void navigate(x.checkoutPath) })
  }

  if (page.items.length === 0) {
    return (
      <EmptyState title="Nothing to pay" action={<ButtonLink to="/groups">See the groups</ButtonLink>}>
        When an auction of one of your groups ends, its final price comes here. You then pay or say no.
      </EmptyState>
    )
  }
  const until = toPay.map((x) => x.payUntil).toSorted()[0]
  return (
    <div className="space-y-4">
      {page.checkout && (
        <div role="status">
          <Notice tone={page.checkout.state === 'approved' ? 'good' : 'warn'}>{page.checkout.text}</Notice>
        </div>
      )}
      {page.items.some((x) => x.answer !== 'no' && needsAddress(x)) && (
        <Notice tone="warn" actions={<ButtonLink to="/household">Add your address</ButtonLink>}>
          Delivery to the door needs your address and phone.
        </Notice>
      )}
      {toPay.length > 1 && (
        <Due
          title={`${toPay.length} prices to pay`}
          deadline={until ? `Until ${time(until)}` : undefined}
          action={
            <Button kind="primary" busy={start.isPending} disabled={toPay.some(blocked)} onClick={() => pay(toPay)}>
              Pay for all, {money(page.toPayTotal)}
            </Button>
          }
        >
          <p className="font-medium">{toPay.map((x) => `${x.product.name} ${money(x.total)}`).join(', ')}</p>
          <p>One approval holds each amount on your test card. No answer means no. What happens then is under “Before you pay”.</p>
        </Due>
      )}
      <ActionError error={start.error} />
      {page.items.map((x) => (
        <ItemCard
          key={x.wishId}
          item={x}
          way={wayOf(x)}
          needsAddress={needsAddress(x)}
          onWay={(way) => setWays((now) => ({ ...now, [x.wishId]: way }))}
          onPay={() => pay([x])}
          paying={start.isPending}
        />
      ))}
      {page.terms.length > 0 && <Terms terms={page.terms} />}
      {page.held > 0 && (
        <p className="flex justify-between gap-4 border-t border-line pt-3 font-semibold tabular-nums">
          <span>Held on your test card now, not taken</span>
          <span>{money(page.held)}</span>
        </p>
      )}
    </div>
  )
}

/** M-6.5: what happens to the money and the delivery, before anything is paid. */
function Terms({ terms }: { terms: string[] }) {
  return (
    <section aria-labelledby="terms" className="space-y-2 rounded-xl bg-well px-4 py-3.5 text-[15px]">
      <h2 id="terms" className="font-semibold">
        Before you pay
      </h2>
      {terms.map((x) => (
        <p key={x} className="max-w-[65ch]">
          {x}
        </p>
      ))}
    </section>
  )
}

function ItemCard({
  item,
  way,
  needsAddress,
  onWay,
  onPay,
  paying,
}: {
  item: PayItem
  way: Way | null
  needsAddress: boolean
  onWay: (way: Way) => void
  onPay: () => void
  paying: boolean
}) {
  const { product } = item
  const [keepWish, setKeepWish] = useState(item.keepWish)
  const [lowering, setLowering] = useState(false)
  const no = useSayNo()
  const choose = useChooseWay()
  const open = item.canPay || item.canNo
  // A yes changes its way at once; before paying the choice goes with the payment.
  const changeWay = (x: Way) => (item.answer === 'yes' ? choose.mutate({ wishId: item.wishId, way: x }) : onWay(x))
  return (
    <Card>
      <article className="space-y-4" aria-labelledby={`pay-${item.wishId}`}>
        <div className="flex items-start gap-3">
          <CategoryTile category={product.category} className="size-12" />
          <div className="min-w-0 flex-1">
            <h2 id={`pay-${item.wishId}`} className="flex flex-wrap items-baseline justify-between gap-x-3 text-lg leading-snug font-semibold">
              <span className="min-w-0 break-words">{product.name}</span>
              <span className="tabular-nums">{money(item.total)}</span>
            </h2>
            <p className="text-[15px]">
              {amount(item.amount, product.unit)} at {money(item.price)} per {product.unit}, everything included
            </p>
            <p className="text-[15px]">
              <ComparisonText comparison={item.comparison} />
            </p>
            {item.aboveBy !== null && item.maxPrice !== null && (
              <p className="text-[15px] font-medium text-warn">
                {money(item.aboveBy)} above your highest price {money(item.maxPrice)}
              </p>
            )}
          </div>
        </div>
        <dl className="grid grid-cols-[minmax(6rem,auto)_minmax(0,1fr)] gap-x-4 gap-y-1.5 text-[15px]">
          <dt className="text-muted">Supplier</dt>
          <dd>
            <SupplierLink supplier={item.supplier} />
          </dd>
          <dt className="text-muted">Delivery</dt>
          <dd>{day(item.deliveryDay)}</dd>
          {open && (
            <>
              <dt className="text-muted">Pay until</dt>
              <dd>{time(item.payUntil)}</dd>
            </>
          )}
        </dl>
        {item.ways.length > 1 && open ? (
          <div className="space-y-1.5">
            <Segmented<Way>
              label={`How ${product.name} comes`}
              showLabel
              value={way ?? ('' as Way)}
              onChange={changeWay}
              options={item.ways.map((x) => ({ value: x, label: wayName[x] }))}
            />
            {way && <p className="text-[15px] text-muted">{wayText(way, item.window, item.point)}</p>}
            <ActionError error={choose.error} />
            {needsAddress && <AddressNeeded />}
          </div>
        ) : (
          way && (
            <div className="space-y-1.5">
              <p className="text-[15px]">{wayText(way, item.window, item.point)}</p>
              {needsAddress && <AddressNeeded />}
            </div>
          )
        )}
        <StatusText status={item.status} />
        {item.result && <p className="font-medium">{item.result}</p>}
        {open && (
          <div className="space-y-3">
            <div className={item.canPay ? 'grid grid-cols-2 gap-2' : 'flex'}>
              {item.canPay && (
                <Button busy={paying} disabled={way === null || needsAddress} onClick={onPay} className="min-h-12">
                  Pay {money(item.total)}
                </Button>
              )}
              {item.canNo && (
                <Button busy={no.isPending} onClick={() => no.mutate({ wishId: item.wishId, keepWish: item.canKeepWish && keepWish })} className="min-h-12">
                  {item.answer === 'yes' ? 'Change to no' : 'No'}
                </Button>
              )}
            </div>
            {item.canPay && way === null && <p className="text-[15px] text-muted">Choose how it comes first.</p>}
            {item.canNo && item.canKeepWish && (
              <Checkbox checked={keepWish} onChange={setKeepWish}>
                Keep my wish for the next group
              </Checkbox>
            )}
            <ActionError error={no.error} />
            {item.canLower && (
              <Button kind="plain" onClick={() => setLowering(true)}>
                Buy less
              </Button>
            )}
          </div>
        )}
      </article>
      {lowering && <LowerDialog item={item} onClose={() => setLowering(false)} />}
    </Card>
  )
}

/** M-6.6 at the item: door delivery is not paid for before the household has an address and a phone. */
function AddressNeeded() {
  return (
    <p className="text-[15px] font-medium text-warn">
      Door delivery needs your address and phone.{' '}
      <Link to="/household" className={linkClass}>
        Add them
      </Link>
    </p>
  )
}

/** P-10: only lower. A lowered yes keeps its yes and holds the new amount (M-6.6). */
function LowerDialog({ item, onClose }: { item: PayItem; onClose: () => void }) {
  const lower = useLowerAmount()
  const { product } = item
  const [value, setValue] = useState<number | null>(item.amount)
  return (
    <Dialog title={`Buy less ${product.name}`} onClose={onClose}>
      <form
        onSubmit={(e) => {
          e.preventDefault()
          if (value !== null) lower.mutate({ wishId: item.wishId, amount: value }, { onSuccess: onClose })
        }}
        className="space-y-4"
      >
        <AmountField
          label="Amount"
          unit={product.unit}
          smallest={product.smallest}
          most={item.amount}
          aboveMost={`You can only lower it. You have ${amount(item.amount, product.unit)} now.`}
          hint="You can only lower it, because the price was won for this quantity."
          value={value}
          onChange={setValue}
          error={fieldError(lower.error, 'amount')}
        />
        {item.answer === 'yes' && <p className="text-[15px]">Your yes stays. The new amount is held in place of the old one.</p>}
        <Actions error={lower.error}>
          <Button type="submit" kind="primary" busy={lower.isPending}>
            Save the amount
          </Button>
          <Button onClick={onClose}>Back</Button>
        </Actions>
      </form>
    </Dialog>
  )
}
