import { useState } from 'react'
import { Navigate } from 'react-router'
import { useCancelPlus, useJoinPlus, usePlus } from '../../api/member'
import type { PlusPage as Plus } from '../../api/types'
import { SaveCardButton, TestPaymentMark } from '../../components/member/parts'
import { ActionError, Button, ButtonLink, ConfirmDialog, Facts, Loaded, Notice, Page, Section } from '../../components/ui'
import { useMe } from '../../layouts/AppShell'
import { day, dayWithYear, money, time } from '../../lib/format'

/** /plus: the optional household membership, PRODUCT.md M-10.3. Only while Plus is switched on. Never says what Ertad earns (G-12). */
export default function PlusPage() {
  const { plusOn, household } = useMe()
  const plus = usePlus()
  if (!plusOn) return <Navigate replace to="/household" />
  return (
    <Page title="Plus" lead={`Membership for your ${household?.kind === 'business' ? 'business' : 'household'}.`} narrow>
      <Loaded query={plus}>{(data) => <Content plus={data} />}</Loaded>
    </Page>
  )
}

function Content({ plus }: { plus: Plus }) {
  const join = useJoinPlus()
  const stop = useCancelPlus()
  const [cancelling, setCancelling] = useState(false)
  const { member } = plus
  // M-10.3: not offered when every order of the last 30 days was paid by the payer. The page then ends on that outcome, with the server's reason.
  // v5.2 review (DESIGN 4, 8): then the reason comes first, under the h1, and the offer follows once, as facts only.
  const closed = !member && !plus.charging && !plus.canJoin
  // A household that never had Plus has nothing "so far": no row of zeros.
  const hadPlus = member !== null || plus.paid > 0 || plus.gotBack > 0
  return (
    <div className="space-y-8 lg:space-y-10">
      {closed && (
        <Notice title="Not offered now">
          <p>{plus.payerText ?? 'Plus is not offered now.'}</p>
          <p className="mt-1">Plus is offered again once your household pays an order with its own card.</p>
        </Notice>
      )}
      {plus.endedText && <Notice tone="warn">{plus.endedText}</Notice>}
      {/* 6.4: the charge waits for the test provider; the page asks again every second for up to 30 s (TECHNICAL.md 17). */}
      {plus.charging && (
        <div role="status">
          <Notice title="Charging your test card…">The fee of {money(plus.fee)} is being charged. This page shows the result by itself.</Notice>
        </div>
      )}
      {/* Once per reviewed period that returned less than its fee, while Plus renews. No pressure either way. */}
      {plus.review && member?.renews && (
        <Notice
          actions={
            <Button busy={stop.isPending} onClick={() => stop.mutate()}>
              Stop Plus
            </Button>
          }
        >
          {plus.review.text}
          <ActionError error={stop.error} />
        </Notice>
      )}
      {closed ? (
        <Section title="What Plus is">
          <Facts items={offer(plus)} />
        </Section>
      ) : (
        <div className="space-y-3">
          <p className="text-lg">{plus.text}</p>
          <Facts items={offer(plus)} />
          <p className="font-medium">{plus.paysOffText}</p>
          {/* M-10.3, P-20 (v5.2): only orders paid by the household's own card count; while a payer link is active the server says why the payer's do not. */}
          {plus.payerText && <p className="text-[15px]">{plus.payerText}</p>}
          <TestPaymentMark />
        </div>
      )}

      {plus.period && (
        <Section title={`This period, ${day(plus.period.from)} to ${day(plus.period.to)}`}>
          <p className="text-[1.75rem] leading-tight font-semibold tabular-nums">{plus.period.text}</p>
          <p className="mt-1 text-[15px] text-muted">Orders count in the period in which their money was taken. Their return comes after delivery.</p>
        </Section>
      )}

      {hadPlus && (
        <Section title="So far">
          <p className="text-lg font-semibold tabular-nums">{plus.netText}</p>
          <p className="mt-1 text-[15px] text-muted">
            Orders paid while you had Plus still get their return after it ends.{' '}
            <ButtonLink kind="plain" to="/savings">
              See your savings
            </ButtonLink>
          </p>
        </Section>
      )}

      {!closed && (
        <Section title={member ? 'Your membership' : 'Join'}>
          {member ? (
            <div className="space-y-4">
              <Facts
                items={[
                  { label: 'Member since', value: dayWithYear(member.since) },
                  {
                    label: member.renews ? (plus.freeText ? 'Next period' : 'Next charge') : 'Ends',
                    value: time(member.paidUntil),
                  },
                ]}
              />
              {/* M-13.4: a period earned as captain waives the next fee; the server says which. */}
              {plus.freeText && member.renews && <p className="font-medium">{plus.freeText}</p>}
              {member.renews ? (
                <Button onClick={() => setCancelling(true)}>Stop Plus</Button>
              ) : (
                <p>Plus runs until {time(member.paidUntil)} and then ends. Nothing more is charged.</p>
              )}
            </div>
          ) : plus.charging ? (
            <p className="text-muted">Waiting for the test provider.</p>
          ) : plus.needsCard ? (
            <div className="space-y-3">
              <p>Plus needs a saved test card for its fee.</p>
              <SaveCardButton returnPath="/plus" kind="primary">
                Save a test card
              </SaveCardButton>
            </div>
          ) : (
            <div className="space-y-3">
              {plus.freeText ? (
                <p>
                  <span className="font-medium">{plus.freeText}</span> After that, {money(plus.fee)} is charged to your saved test card every 30 days until you
                  stop.
                </p>
              ) : (
                <p>{money(plus.fee)} is charged to your saved test card now, and again every 30 days until you stop.</p>
              )}
              <Button kind="primary" busy={join.isPending} onClick={() => join.mutate()}>
                {plus.freeText ? 'Join Plus free' : `Join Plus for ${money(plus.fee)}`}
              </Button>
              <ActionError error={join.error} />
            </div>
          )}
        </Section>
      )}
      {cancelling && member && <CancelDialog paidUntil={member.paidUntil} onClose={() => setCancelling(false)} />}
    </div>
  )
}

/** The offer as two facts: what it costs and what comes back. */
const offer = (plus: Plus) => [
  { label: 'Fee', value: `${money(plus.fee)} per 30 days` },
  {
    label: 'You get back',
    value: `${plus.returnPercent} % of what you pay for orders, to your card`,
  },
]

function CancelDialog({ paidUntil, onClose }: { paidUntil: string; onClose: () => void }) {
  const cancel = useCancelPlus()
  return (
    <ConfirmDialog
      title="Stop Plus?"
      confirm="Stop Plus"
      busy={cancel.isPending}
      error={cancel.error}
      onConfirm={() => cancel.mutate(undefined, { onSuccess: onClose })}
      onClose={onClose}
    >
      <p>It runs until {time(paidUntil)}, then nothing more is charged. Orders paid until then still get their return.</p>
    </ConfirmDialog>
  )
}
