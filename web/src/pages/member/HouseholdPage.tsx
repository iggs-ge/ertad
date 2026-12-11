import { useState } from 'react'
import { useNewRecoveryCode } from '../../api/account'
import { useHousehold, useRemoveCard } from '../../api/member'
import type { HouseholdPage as Household } from '../../api/types'
import { AreaSection } from '../../components/member/household/AreaSection'
import { DeleteAccount } from '../../components/member/household/DeleteAccount'
import { HomeForm } from '../../components/member/household/HomeForm'
import { People } from '../../components/member/household/People'
import { CaptainSection, PayerSection } from '../../components/member/household/PayerCaptain'
import { SaveCardButton } from '../../components/member/parts'
import { RecoveryCodeNotice } from '../../components/RecoveryCode'
import { Icon } from '../../components/icons'
import { ActionError, Button, ConfirmDialog, Loaded, Page, Section } from '../../components/ui'
import { useMe } from '../../layouts/AppShell'
import { dayOf, dayWithYear, time } from '../../lib/format'

/** /household: PRODUCT.md M-10.1, M-10.2 */
export default function HouseholdPage() {
  const household = useHousehold()
  return (
    <Page title={household.data?.name ?? 'Household'} lead="Everybody in the household sees and does the same." narrow>
      <Loaded query={household}>
        {(data) => (
          <div className="space-y-8 lg:space-y-10">
            <HomeForm key={data.areaId} household={data} />
            <People household={data} />
            {/* v5: left out while the server does not send them (an older server) or does not answer their actions yet. */}
            {data.payer && <PayerSection payer={data.payer} />}
            {data.captain && <CaptainSection household={data} captain={data.captain} />}
            <RecoverySection household={data} />
            <AreaSection household={data} />
            <Card household={data} />
            <History history={data.history} />
            <DeleteAccount />
          </div>
        )}
      </Loaded>
    </Page>
  )
}

/** M-10.2: no card number anywhere, only that a test card is saved. */
function Card({ household }: { household: Household }) {
  const remove = useRemoveCard()
  const { plusOn } = useMe()
  const [asking, setAsking] = useState(false)
  // M-12.3 and 8.9: with an Active payer the server says where automatic yeses are held (its card, or asked); never on this one.
  const payerLine = household.payer?.holds ?? null
  return (
    <Section title="Payment" hint="Test payment: no real money.">
      {household.card ? (
        <div className="space-y-3">
          <p className="flex flex-wrap items-center justify-between gap-3">
            <span className="text-lg font-semibold">Test card, saved {dayWithYear(dayOf(household.card.savedAt))}</span>
            <Button kind="danger" onClick={() => setAsking(true)}>
              Remove
            </Button>
          </p>
          <p className="text-[15px] text-muted">{payerLine ?? 'With it, we can hold the price for you when you buy automatically.'}</p>
        </div>
      ) : (
        <div className="space-y-3">
          <p>{payerLine ? `No saved test card of your own. ${payerLine}` : 'No saved test card. Without one, every price is asked, also when you chose to buy automatically.'}</p>
          <SaveCardButton returnPath="/household" kind="primary" />
        </div>
      )}
      {asking && (
        <ConfirmDialog
          danger
          title="Remove the saved test card?"
          confirm="Remove the card"
          busy={remove.isPending}
          error={remove.error}
          onConfirm={() => remove.mutate(undefined, { onSuccess: () => setAsking(false) })}
          onClose={() => setAsking(false)}
        >
          <p>{payerLine ?? 'Until you save a new one, we ask you for every price, also where you chose to buy automatically.'}</p>
          {plusOn && <p>If you have Plus, it ends at the end of the paid period.</p>}
        </ConfirmDialog>
      )}
    </Section>
  )
}

/** M-1: a new recovery code; the old one stops working. Shown once. */
function RecoverySection({ household }: { household: Household }) {
  const make = useNewRecoveryCode('member')
  const [asking, setAsking] = useState(false)
  return (
    <Section title="Recovery code" hint="With your email and this code you set a new password yourself, if you forget it.">
      {make.data ? (
        <RecoveryCodeNotice code={make.data.code} onSaved={() => make.reset()} />
      ) : (
        <div className="space-y-3">
          {household.recoveryDue && <p className="font-medium text-warn">You have not saved your recovery code yet. Make one and keep it somewhere safe.</p>}
          <p>{household.recoveryCodeAt ? `Your code was made on ${dayWithYear(dayOf(household.recoveryCodeAt))}.` : 'You have no recovery code yet.'}</p>
          <Button onClick={() => (household.recoveryCodeAt ? setAsking(true) : make.mutate())} busy={make.isPending}>
            {household.recoveryCodeAt ? 'Make a new recovery code' : 'Make a recovery code'}
          </Button>
          <ActionError error={make.error} />
        </div>
      )}
      {asking && (
        <ConfirmDialog
          title="Make a new recovery code?"
          confirm="Make a new code"
          busy={make.isPending}
          error={make.error}
          onConfirm={() => make.mutate(undefined, { onSuccess: () => setAsking(false) })}
          onClose={() => setAsking(false)}
        >
          <p>Your old code stops working at once. We show the new one only once.</p>
        </ConfirmDialog>
      )}
    </Section>
  )
}

/** G-13: folded under its heading, so the settings above are the page; the newest 5 when opened, the rest on request. */
function History({ history }: { history: Household['history'] }) {
  const [all, setAll] = useState(false)
  const shown = all ? history : history.slice(0, 5)
  if (history.length === 0) return null
  return (
    <details className="group">
      <summary className="flex min-h-12 cursor-pointer list-none items-center justify-between gap-3 rounded-xl border border-line bg-surface px-4 font-medium sm:px-5 [&::-webkit-details-marker]:hidden">
        <span>
          Who did what <span className="font-normal text-muted">· {history.length}</span>
        </span>
        <Icon name="down" className="size-4.5 text-muted transition-transform duration-150 group-open:rotate-180" />
      </summary>
      <ul className="mt-4 space-y-3">
        {shown.map((x, i) => (
          <li key={i}>
            <p className="wrap-anywhere">
              <strong className="font-semibold">{x.who}:</strong> {x.text}
            </p>
            <p className="text-sm text-muted">{time(x.at)}</p>
          </li>
        ))}
      </ul>
      {history.length > shown.length && (
        <Button className="mt-4" onClick={() => setAll(true)}>
          Show the last {history.length}
        </Button>
      )}
    </details>
  )
}
