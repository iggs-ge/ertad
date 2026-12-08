import { useState } from 'react'
import { useNavigate } from 'react-router'
import { useSellTerms } from '../../api/account'
import { useChoosePlan, useRemoveCard } from '../../api/supplier'
import type { SupplierMoney } from '../../api/types'
import { day, money, time } from '../../lib/format'
import { paymentState, planName } from '../../lib/labels'
import { useToast } from '../toast'
import { ActionError, Button, ConfirmDialog, Facts, Notice, Section, Tag } from '../ui'

/** P-15: Free or Pro. Pro is charged now on the test provider's page; back to Free counts from the next period. */
export function Plan({ money: x }: { money: SupplierMoney }) {
  const choose = useChoosePlan()
  const removeCard = useRemoveCard()
  const navigate = useNavigate()
  const toast = useToast()
  const [ask, setAsk] = useState<'free' | 'card' | null>(null)
  // The server's plan texts start with the fee: the name stands before them, as on /sell.
  const plans = useSellTerms().data?.plans ?? []
  const free = plans.find((t) => t.plan === 'free')
  const reduction = plans.find((t) => t.plan === 'pro')?.reduction ?? 0
  if (!x.plansOn) {
    return (
      <Section title="Plan">
        <p>Plans are switched off: you have no limits and the normal commission, free of charge.</p>
      </Section>
    )
  }
  return (
    <Section title="Plan" actions={<Tag tone={x.plan === 'pro' ? 'good' : 'neutral'}>{planName[x.plan]}</Tag>}>
      <div className="grid grid-cols-[minmax(0,1fr)] gap-6 lg:grid-cols-2">
        <div className="space-y-3">
          {x.plan === 'free' ? (
            <>
              <ul className="max-w-[65ch] space-y-1">
                {plans.map((t) => (
                  <li key={t.plan}>
                    <strong className="font-semibold">{planName[t.plan]}</strong>: {t.text}
                  </li>
                ))}
              </ul>
              {x.proCompare && <p className="max-w-[65ch] font-medium">{x.proCompare}</p>}
              <Button
                kind="primary"
                busy={choose.isPending}
                onClick={() =>
                  choose.mutate('pro', {
                    onSuccess: (answer) => answer.checkout && void navigate(answer.checkout.checkoutPath),
                  })
                }
              >
                Switch to Pro for {money(x.proFee)}
              </Button>
              <p className="text-sm text-muted">Opens the test provider. Nothing is charged before you approve there.</p>
            </>
          ) : (
            x.pro && (
              <>
                <Facts
                  items={[
                    { label: 'Fee', value: `${money(x.pro.fee)} per 30 days` },
                    { label: 'Paid until', value: time(x.pro.paidUntil) },
                    {
                      label: 'Next period',
                      value: x.pro.renews ? 'Charged at the start' : 'Free from then on',
                    },
                  ]}
                />
                {x.pro.renews && <Button onClick={() => setAsk('free')}>Back to Free from the next period</Button>}
              </>
            )
          )}
          {!ask && <ActionError error={choose.error} />}
        </div>
        <div className="space-y-3">
          <h3 className="text-lg font-semibold">Saved test payment method</h3>
          {x.card ? (
            <>
              <p>Test card, saved {day(x.card.savedAt.slice(0, 10))}. Used for the next Pro charge.</p>
              <Button onClick={() => setAsk('card')}>Remove</Button>
            </>
          ) : (
            <p className="text-muted">None. It is saved when you approve Pro.</p>
          )}
          {x.charges.length > 0 && (
            <>
              <h3 className="pt-2 text-lg font-semibold">Pro charges</h3>
              <ul className="divide-y divide-line border-y border-line">
                {x.charges.map((c, i) => (
                  <li key={i} className="flex justify-between gap-3 py-2 tabular-nums">
                    <span>{time(c.at)}</span>
                    <span>
                      {money(c.amount)} {c.state !== 'succeeded' && <Tag tone={paymentState[c.state].tone}>{paymentState[c.state].label}</Tag>}
                    </span>
                  </li>
                ))}
              </ul>
            </>
          )}
        </div>
      </div>
      {ask === 'free' && (
        <ConfirmDialog
          title="Back to Free?"
          confirm="Back to Free"
          busy={choose.isPending}
          error={choose.error}
          onClose={() => setAsk(null)}
          onConfirm={() =>
            choose.mutate('free', {
              onSuccess: () => (
                toast({
                  text: 'You go back to Free at the end of this period',
                }),
                setAsk(null)
              ),
            })
          }
        >
          <p>Pro runs until the end of the paid period. Then the limits of Free count.</p>
          {free && (
            <p>
              <strong className="font-semibold">{planName.free}</strong>: {free.text}
            </p>
          )}
          <p>Before your next bid in a new auction you keep only the areas Free allows.</p>
        </ConfirmDialog>
      )}
      {ask === 'card' && (
        <ConfirmDialog
          title="Remove the saved test payment method?"
          confirm="Remove"
          danger
          busy={removeCard.isPending}
          error={removeCard.error}
          onClose={() => setAsk(null)}
          onConfirm={() => removeCard.mutate({}, { onSuccess: () => setAsk(null) })}
        >
          <p>The next Pro charge then fails, and you are on Free from then on.</p>
        </ConfirmDialog>
      )}
      {x.plan === 'pro' && reduction > 0 && (
        <Notice>
          Your commission is {reduction} {reduction === 1 ? 'point' : 'points'} lower in auctions where you first bid while on Pro.
        </Notice>
      )}
    </Section>
  )
}
