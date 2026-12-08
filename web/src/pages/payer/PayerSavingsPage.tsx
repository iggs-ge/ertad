import { usePayerSavings } from '../../api/payer'
import { MonthBars, NameBars } from '../../components/charts'
import { EmptyState, Loaded, Page, Section } from '../../components/ui'
import { useMe } from '../../layouts/AppShell'
import { money } from '../../lib/format'
import { categoryNameIn } from '../../lib/labels'
import { sinceFirst } from '../../components/member/parts'
import { useState } from 'react'
import { useHouseholdId } from './parts'

/** /payer/h/:householdId/savings: what the orders this payer paid saved against shop prices (no Plus rows). */
export default function PayerSavingsPage() {
  const id = useHouseholdId()
  const savings = usePayerSavings(id)
  const { categories, today } = useMe()
  const [chosen, setChosen] = useState(today.slice(0, 7))
  return (
    <Page title="Savings" lead="On the orders you paid, compared with dated shop prices." narrow>
      <Loaded query={savings}>
        {(x) =>
          x.categories.length === 0 && x.notCompared === 0 ? (
            <EmptyState title="Nothing saved yet">After the first delivered order you see here what it cost less, or more, than in a shop.</EmptyState>
          ) : (
            <div className="space-y-8 lg:space-y-10">
              <dl className="flex flex-wrap gap-x-12 gap-y-3">
                <div>
                  <dt className="text-muted">This month</dt>
                  <dd className="text-[1.75rem] leading-tight font-semibold tabular-nums">{money(x.thisMonth)}</dd>
                </div>
                <div>
                  <dt className="text-muted">In total</dt>
                  <dd className="text-[1.75rem] leading-tight font-semibold tabular-nums">{money(x.total)}</dd>
                </div>
              </dl>
              <MonthBars label="Saved each month" months={sinceFirst(x.months).map((m) => ({ month: m.month, value: m.saved }))} chosen={chosen} onChoose={setChosen} />
              {x.categories.length > 0 && (
                <Section title="By kind">
                  <NameBars items={x.categories.map((c) => ({ name: categoryNameIn(categories, c.category), value: c.saved, text: money(c.saved) }))} />
                </Section>
              )}
              <Section title="How we calculate this">
                <div className="max-w-[65ch] space-y-2">
                  {x.method.map((m) => (
                    <p key={m}>{m}</p>
                  ))}
                </div>
              </Section>
            </div>
          )
        }
      </Loaded>
    </Page>
  )
}
