import { useParams } from 'react-router'
import { useAdminHousehold } from '../../api/admin'
import { Facts, Loaded, Notice, Page, Section } from '../../components/ui'
import { count } from '../../components/work'

/**
 * /admin/households/:id: a household as the admin sees it (TECHNICAL 16, Y-9): home or business, its payer, whether it is a captain,
 * its claims, and the accounts linked to it by a shared card or address. Never its orders here; those are under Cases and Payments.
 */
export default function HouseholdPage() {
  const query = useAdminHousehold(Number(useParams().id))
  return (
    <Loaded query={query}>
      {(x) => (
        <Page title={x.name} back={{ to: '/admin/cases', label: 'Cases' }}>
          <Facts
            items={[
              { label: 'Kind', value: x.kind === 'business' ? 'Business' : 'Home' },
              { label: 'Area', value: x.areaName },
              { label: 'Paid by', value: x.payer ?? 'Itself' },
              // Version 5.2: the server's sentence names the role, its end and the captain claims that hold a new start back; null when never captain.
              { label: 'Building captain', value: x.captainText ?? (x.captain ? 'Yes' : 'No') },
              { label: 'Refunded claims, 90 days', value: String(x.claims) },
            ]}
          />
          <Section title="Linked accounts" hint="Households and suppliers that share a card or an address with this one. They share one claim record (Y-9).">
            {x.linked.length > 0 ? (
              <>
                <p className="mb-2 text-[15px]">{count(x.linked.length, 'linked account')}</p>
                <ul className="list-disc space-y-1 pl-5">
                  {x.linked.map((l) => (
                    <li key={l}>{l}</li>
                  ))}
                </ul>
              </>
            ) : (
              <Notice>No other account shares its card or address.</Notice>
            )}
          </Section>
        </Page>
      )}
    </Loaded>
  )
}
