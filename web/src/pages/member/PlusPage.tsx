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
  const { plusOn } = useMe()
  const plus = usePlus()
  if (!plusOn) return <Navigate replace to="/household" />
  return (
    <Page title="Plus" lead="Membership for your household. You can stop it with one tap." narrow>
      <Loaded query={plus}>{(data) => <Content plus={data} />}</Loaded>
    </Page>
  )
}

function Content({ plus }: { plus: Plus }) {
  const join = useJoinPlus()
  const stop = useCancelPlus()
  const [cancelling, setCancelling] = useState(false)
  const { member } = plus
  return (
    <div className="space-y-8 lg:space-y-10">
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
      <div className="space-y-3">
        <p className="text-lg">{plus.text}</p>
        <Facts
          items={[
            { label: 'Fee', value: `${money(plus.fee)} per 30 days` },
            { label: 'You get back', value: `${plus.returnPercent} % of what you pay for orders, to your card` },
          ]}
        />
        <p className="font-medium">{plus.paysOffText}</p>
        <TestPaymentMark />
      </div>

      {plus.period && (
        <Section title={`This period, ${day(plus.period.from)} to ${day(plus.period.to)}`}>
          <p className="text-[1.75rem] leading-tight font-semibold tabular-nums">{plus.period.text}</p>
          <p className="mt-1 text-[15px] text-muted">Orders count in the period in which their money was taken. Their return comes after delivery.</p>
        </Section>
      )}

      <Section title="So far">
        <p className="text-lg font-semibold tabular-nums">{plus.netText}</p>
        <p className="mt-1 text-[15px] text-muted">
          Orders paid while you had Plus still get their return after it ends. <ButtonLink kind="plain" to="/savings">See your savings</ButtonLink>
        </p>
      </Section>

      <Section title={member ? 'Your membership' : 'Join'}>
        {member ? (
          <div className="space-y-4">
            <Facts
              items={[
                { label: 'Member since', value: dayWithYear(member.since) },
                { label: member.renews ? 'Next charge' : 'Ends', value: time(member.paidUntil) },
              ]}
            />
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
          plus.canJoin && (
            <div className="space-y-3">
              <p>{money(plus.fee)} is charged to your saved test card now, and again every 30 days until you stop.</p>
              <Button kind="primary" busy={join.isPending} onClick={() => join.mutate()}>
                Join Plus for {money(plus.fee)}
              </Button>
              <ActionError error={join.error} />
            </div>
          )
        )}
      </Section>
      {cancelling && member && <CancelDialog paidUntil={member.paidUntil} onClose={() => setCancelling(false)} />}
    </div>
  )
}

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
