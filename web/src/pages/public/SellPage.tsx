import { useSellDemand, useSellTerms } from '../../api/account'
import type { SellDemand } from '../../api/types'
import { commissionText } from '../../components/supplier/commission'
import { ButtonLink, cellClass, Loaded, numberCellClass, Page, RowList, rowClass, Section, Table } from '../../components/ui'
import { count } from '../../components/work'
import { useCategoryInfo } from '../../components/supplier/categories'
import { planName } from '../../lib/labels'

/** /sell: PRODUCT.md S-1, the start for suppliers. */
export default function SellPage() {
  const terms = useSellTerms()
  const demand = useSellDemand()
  const categories = useCategoryInfo()
  return (
    <Page
      title="Sell to many households at once"
      narrow
      lead="Households of an area say what they need. Ertad adds them up into one order. Suppliers bid in a live auction; the lowest price wins. Households pay online before you deliver."
    >
      <ButtonLink kind="primary" to="/sell/sign-up" className="max-sm:w-full">
        Sign up as a supplier
      </ButtonLink>
      <Section title="What households want now" hint="Real groups of this version, counted by the server. Prices are made in the auction.">
        <Loaded query={demand} rows={3}>
          {(x) => <Demand demand={x} />}
        </Loaded>
      </Section>
      <Section title="How it works">
        <ol className="list-decimal space-y-2 pl-5">
          <li>Sign up in a few minutes and connect a payout account of the test provider.</li>
          <li>Bid an all-inclusive price per unit. Everyone sees the lowest price, never who bid it; the lowest at the end wins.</li>
          <li>Households pay first. You deliver, or visit for a service, and type each household’s code.</li>
          <li>You are paid by itself once the time to report a problem has ended. The money waits at the payment provider, not with Ertad.</li>
        </ol>
      </Section>
      {categories.list.length > 0 && (
        <Section title="What you can sell">
          <p className="max-w-[65ch]">
            {categories.list
              .map((c) => (c.kind === 'service' ? `${c.name} (visits by building or street)` : c.name))
              .join(', ')}
            .
          </p>
        </Section>
      )}
      <Loaded query={terms}>
        {(x) => (
          // Inside Loaded the spacing of Page does not reach the sections, so they keep it here (DESIGN.md 2).
          <div className="space-y-8 lg:space-y-10">
            <Section title="Commission" hint="Households see one all-inclusive price.">
              {x.commissionOn ? <p className="max-w-[65ch]">{commissionText}</p> : <p>No commission at the moment.</p>}
            </Section>
            {x.plans && (
              <Section title="Plans">
                <ul className="space-y-1.5">
                  {x.plans.map((p) => (
                    <li key={p.plan}>
                      <strong className="font-semibold">{planName[p.plan]}</strong>: {p.text}
                    </li>
                  ))}
                </ul>
              </Section>
            )}
            {/* The full rules, one tap away: the page itself stays short. */}
            <details className="max-w-[65ch] space-y-4">
              <summary className="flex min-h-11 cursor-pointer items-center text-lg font-semibold text-accent">The rules in full</summary>
              <div className="space-y-4 pt-2">
                <p>
                  <strong className="font-semibold">Payout.</strong> {x.payoutText}
                </p>
                <p>
                  <strong className="font-semibold">While you are new.</strong> {x.newSupplierText}
                </p>
                <p className="font-medium">{x.noDirectDeals}</p>
                <p className="font-semibold">Money back to households</p>
                <ul className="list-disc space-y-1.5 pl-5">
                  {x.refundRules.map((r) => (
                    <li key={r}>{r}</li>
                  ))}
                </ul>
              </div>
            </details>
          </div>
        )}
      </Loaded>
    </Page>
  )
}

/**
 * S-1.1: the open demand per area and category, and where groups stopped because nobody bid.
 * On a phone one line per area and category, so households and the groups without a bid are not cut off in a table.
 */
function Demand({ demand }: { demand: SellDemand }) {
  const { name } = useCategoryInfo()
  if (demand.rows.length === 0) return <p className="text-muted">No group is open right now. Groups start when households say what they want.</p>
  return (
    <>
      <div className="sm:hidden">
        <RowList>
          {demand.rows.map((x) => (
            <li key={`${x.area}-${x.category}`} className={rowClass}>
              <p className="font-medium">
                {x.area} · {name(x.category)}
              </p>
              {x.groups > 0 && (
                <p className="text-[15px] tabular-nums">
                  {count(x.households, 'household')} in {count(x.groups, 'open group')}
                </p>
              )}
              {x.noBid > 0 && (
                <p className="text-[15px] text-muted tabular-nums">
                  {count(x.noBid, 'group')} stopped without a bid in the last {demand.noBidDays} days
                </p>
              )}
            </li>
          ))}
        </RowList>
      </div>
      <div className="max-sm:hidden">
        <Table
          label="Demand per area and category"
          head={[{ text: 'Area' }, { text: 'Category' }, { text: 'Open groups', right: true }, { text: 'Households', right: true }, { text: `No bid, last ${demand.noBidDays} days`, right: true }]}
        >
          {demand.rows.map((x) => (
            <tr key={`${x.area}-${x.category}`}>
              <td className={cellClass}>{x.area}</td>
              <td className={cellClass}>{name(x.category)}</td>
              <td className={numberCellClass}>{x.groups}</td>
              <td className={numberCellClass}>{x.households}</td>
              <td className={numberCellClass}>{x.noBid}</td>
            </tr>
          ))}
        </Table>
      </div>
    </>
  )
}
