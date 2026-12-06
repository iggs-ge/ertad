import { useSellTerms } from '../../api/account'
import { ButtonLink, Loaded, Page, Section } from '../../components/ui'
import { rate } from '../../components/work'
import { categoryName } from '../../lib/labels'

/** /sell: PRODUCT.md S-1, the start for suppliers. */
export default function SellPage() {
  const terms = useSellTerms()
  return (
    <Page
      title="Sell to many households at once"
      narrow
      lead="Households of an area say what they need. Ertad adds them up into one order. Suppliers bid in a live auction; the lowest price wins. Households pay online before you deliver."
    >
      <ButtonLink kind="primary" to="/sell/sign-up" className="max-sm:w-full">
        Sign up as a supplier
      </ButtonLink>
      <Section title="How it works">
        <ol className="list-decimal space-y-2 pl-5">
          <li>Sign up in a few minutes: company, categories, areas, how you deliver. Connect a payout account of the test provider.</li>
          <li>See the groups of your categories and areas, with quantity and households. Bid an all-inclusive price per unit.</li>
          <li>Every supplier sees the lowest price, never who bid it. The lowest price at the end wins.</li>
          <li>Households pay. You accept the order, deliver to the door or at your pickup point, and type each household's code.</li>
          <li>You are paid 48 hours after delivery, minus the commission. No chasing anyone.</li>
        </ol>
      </Section>
      <Loaded query={terms}>
        {(x) => (
          <>
            <Section title="Commission" hint="Taken out of your payout. Households see one all-inclusive price.">
              {x.commissionOn ? (
                <ul className="divide-y divide-line rounded-xl border border-line bg-surface">
                  {x.categories.map((c) => (
                    <li key={c.category} className="flex justify-between gap-4 px-4 py-2.5">
                      <span>{categoryName[c.category]}</span>
                      <span className="tabular-nums">{rate(c.commissionPercent)}</span>
                    </li>
                  ))}
                </ul>
              ) : (
                <p>No commission at the moment.</p>
              )}
            </Section>
            {x.plans && (
              <Section title="Plans">
                <ul className="space-y-1.5">
                  {x.plans.map((p) => (
                    <li key={p.plan}>{p.text}</li>
                  ))}
                </ul>
              </Section>
            )}
          </>
        )}
      </Loaded>
    </Page>
  )
}
