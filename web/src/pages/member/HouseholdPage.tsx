import { useState } from 'react'
import { useHousehold, useRemoveCard } from '../../api/member'
import type { HouseholdPage as Household } from '../../api/types'
import { AreaSection } from '../../components/member/household/AreaSection'
import { DeleteAccount } from '../../components/member/household/DeleteAccount'
import { HomeForm } from '../../components/member/household/HomeForm'
import { People } from '../../components/member/household/People'
import { SaveCardButton } from '../../components/member/parts'
import { Button, ConfirmDialog, Loaded, Page, Section } from '../../components/ui'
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
          <p className="text-[15px] text-muted">With it, we can hold the price for you when you buy automatically.</p>
        </div>
      ) : (
        <div className="space-y-3">
          <p>No saved test card. Without one, every price is asked, also when you chose to buy automatically.</p>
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
          <p>Until you save a new one, we ask you for every price, also where you chose to buy automatically.</p>
          {plusOn && <p>If you have Plus, it ends at the end of the paid period.</p>}
        </ConfirmDialog>
      )}
    </Section>
  )
}

function History({ history }: { history: Household['history'] }) {
  const [all, setAll] = useState(false)
  const shown = all ? history : history.slice(0, 5)
  return (
    <Section title="Who did what">
      {history.length === 0 && <p className="text-muted">Nothing yet.</p>}
      <ul className="space-y-3">
        {shown.map((x, i) => (
          <li key={i}>
            <p className="break-words">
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
    </Section>
  )
}
