import { Navigate } from 'react-router'
import { usePayerHome } from '../../api/payer'
import type { PayerHome } from '../../api/types'
import { FarWindow } from '../../components/group'
import { ButtonLink, Due, EmptyState, LinkRow, Loaded, Notice, Page, RowList, Section } from '../../components/ui'
import { useMe } from '../../layouts/AppShell'
import { time } from '../../lib/format'
import { InviteHome, MonthLine, NoRecoveryNotice } from './parts'

/** /payer: PRODUCT.md M-12. The homes this payer pays for; with one Active link it opens that one. */
export default function PayerHomePage() {
  const { user } = useMe()
  const home = usePayerHome()
  return (
    <Page title={`Hello ${user?.name}`}>
      <Loaded query={home}>{(data) => (data.households.length === 1 && data.invitations.length === 0 ? <Navigate replace to={`/payer/h/${data.households[0].id}`} /> : <Content home={data} />)}</Loaded>
    </Page>
  )
}

function Content({ home }: { home: PayerHome }) {
  const due = home.households.find((x) => x.toPay > 0)
  return (
    <div className="space-y-8 lg:space-y-10">
      {due && (
        <Due
          title={due.text}
          action={
            <ButtonLink kind="primary" to={`/payer/h/${due.id}/pay`}>
              Pay for {due.name}
            </ButtonLink>
          }
        />
      )}
      <NoRecoveryNotice home={home} />
      {home.invitations.length > 0 && (
        <Notice title="Homes that asked you to pay">
          {home.invitations.map((x) => (
            <p key={x.householdName}>
              {x.householdName}: open the link they sent you, until {time(x.expiresAt)}.
            </p>
          ))}
        </Notice>
      )}
      {home.households.length === 0 ? (
        <EmptyState title="You pay for no home yet">Ask the family in Georgia to make a link for you on their Household page and open it here, or invite them below.</EmptyState>
      ) : (
        <Section title="Homes you pay for">
          <ul className="space-y-3">
            {home.households.map((x) => (
              <li key={x.id} className="overflow-hidden rounded-xl border border-line bg-surface">
                <FarWindow name={x.name} area={x.areaName} />
                <RowList>
                  <LinkRow to={`/payer/h/${x.id}`}>
                    <span className="block text-[15px]">{x.ended ?? x.text}</span>
                  </LinkRow>
                </RowList>
              </li>
            ))}
          </ul>
        </Section>
      )}
      <MonthLine month={home.month} />
      <InviteHome title={home.households.length === 0 ? 'Invite the family' : 'Pay for another home'} />
      {home.newText && <p className="max-w-[65ch] text-[15px] text-muted">{home.newText}</p>}
      {home.record.autosStopped && <Notice tone="warn">{home.record.autosStopped.text}</Notice>}
    </div>
  )
}
