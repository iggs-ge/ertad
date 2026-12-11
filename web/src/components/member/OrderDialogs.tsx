import { useId, useState } from 'react'
import { useRateOrder, useReportProblem } from '../../api/member'
import type { OrderPage, ProblemKind } from '../../api/types'
import { hours, amount as inUnit } from '../../lib/format'
import { useMe } from '../../layouts/AppShell'
import { problemKind } from '../../lib/labels'
import { AmountField, fieldError, Segmented, TextArea } from '../forms'
import { Icon } from '../icons'
import { useToast } from '../toast'
import { Actions, Button, Dialog } from '../ui'

/** M-8.5: kind, amount concerned (at most what is left), text. The kinds come from the server: after "not collected" they are others. */
export function ProblemDialog({ order, onClose }: { order: OrderPage; onClose: () => void }) {
  const { product } = order
  const { terms } = useMe()
  const report = useReportProblem()
  const toast = useToast()
  const [kind, setKind] = useState<ProblemKind>(order.reportKinds[0])
  const [quantity, setQuantity] = useState<number | null>(order.reportMost)
  const [text, setText] = useState('')
  // S-9.4: a visit is one piece of work, so a service problem concerns all of it; "Not finished" may get a part offered by the supplier (R-4).
  const all = product.unit === 'visit' || kind === 'didNotGet' || kind === 'wasAtHome' || kind === 'goodsNotThere' || kind === 'noOneCame'
  // R-10: after the captain's code the server names the kinds that are captain claims (no refund, on the captain's record); other kinds go to the supplier.
  const captainClaim = order.captainClaim?.kinds.includes(kind) ? order.captainClaim.text : null
  return (
    <Dialog title={`Problem with ${product.name}`} onClose={onClose}>
      <form
        className="space-y-5"
        onSubmit={(e) => {
          e.preventDefault()
          const amount = all ? order.reportMost : quantity
          if (amount === null) return
          report.mutate(
            { id: order.id, kind, quantity: amount, text: text.trim() },
            {
              onSuccess: () => {
                toast({ text: captainClaim ? 'Your report is sent. It counts on your captain’s record.' : `Your problem is reported. The supplier answers within ${hours(terms.supplierAnswerHours)}.` })
                onClose()
              },
            },
          )
        }}
      >
        <Segmented label="What is wrong?" showLabel value={kind} onChange={setKind} options={order.reportKinds.map((x) => ({ value: x, label: problemKind[x] }))} />
        {all ? (
          <p>This concerns all of it: {inUnit(order.reportMost, product.unit)}.</p>
        ) : (
          <AmountField
            label="How much of it"
            unit={product.unit}
            smallest={Math.min(product.smallest, order.reportMost)}
            most={order.reportMost}
            aboveMost={`You can report at most ${inUnit(order.reportMost, product.unit)} for this order.`}
            hint={`You can report at most ${inUnit(order.reportMost, product.unit)} for this order.`}
            value={quantity}
            onChange={setQuantity}
            error={fieldError(report.error, 'quantity')}
          />
        )}
        <TextArea label="What happened" rows={3} required value={text} onChange={setText} error={fieldError(report.error, 'text')} />
        {captainClaim ? (
          <p className="text-[15px]">{captainClaim}</p>
        ) : (
          <>
            <p className="text-[15px] text-muted">
              The supplier accepts it, offers a part or disputes it within {hours(terms.supplierAnswerHours)}. Without an answer you get the money back by itself. {order.refundTo ?? 'Money back goes to your test card.'}
            </p>
            {/* M-8.5: the rule of R-6 with the household's own count, as the server writes it. */}
            <p className="text-[15px]">{order.claimRule}</p>
          </>
        )}
        <Actions error={report.error}>
          <Button type="submit" kind="primary" busy={report.isPending}>
            Report the problem
          </Button>
          <Button onClick={onClose}>Back</Button>
        </Actions>
      </form>
    </Dialog>
  )
}

const starNames = ['Very bad', 'Bad', 'In order', 'Good', 'Very good']

/** M-8.6 */
export function RateDialog({ order, onClose }: { order: OrderPage; onClose: () => void }) {
  const rate = useRateOrder()
  const name = useId()
  const [stars, setStars] = useState(0)
  const [text, setText] = useState('')
  return (
    <Dialog title={`Rate ${order.supplierName ?? 'the supplier'}`} onClose={onClose}>
      <form
        className="space-y-5"
        onSubmit={(e) => {
          e.preventDefault()
          if (stars > 0) rate.mutate({ id: order.id, stars, text: text.trim() || null }, { onSuccess: onClose })
        }}
      >
        <fieldset>
          <legend className="mb-1 font-medium">How was it?</legend>
          <div className="flex items-center">
            {starNames.map((label, i) => (
              <label key={label} className="relative grid size-11 place-items-center rounded-lg hover:bg-well has-focus-visible:outline-3 has-focus-visible:outline-accent">
                <input type="radio" name={name} aria-label={`${i + 1} of 5, ${label.toLowerCase()}`} checked={stars === i + 1} onChange={() => setStars(i + 1)} className="absolute inset-0 opacity-0" />
                <Star on={i < stars} className="size-7" />
              </label>
            ))}
          </div>
          <p className="min-h-6 text-[15px] text-muted">{stars > 0 && starNames[stars - 1]}</p>
        </fieldset>
        <TextArea label="Anything to add? (optional)" rows={2} value={text} onChange={setText} error={fieldError(rate.error, 'text')} />
        <p className="text-[15px] text-muted">It counts for the public profile of the supplier. Your text is shown there without your name. You can rate once.</p>
        <Actions error={rate.error}>
          <Button type="submit" kind="primary" busy={rate.isPending} disabled={stars === 0}>
            Send the rating
          </Button>
          <Button onClick={onClose}>Back</Button>
        </Actions>
      </form>
    </Dialog>
  )
}

export const Star = ({ on, className }: { on: boolean; className: string }) => (
  <span className={on ? 'text-accent [&_svg]:fill-current' : 'text-edge'}>
    <Icon name="star" className={className} />
  </span>
)
