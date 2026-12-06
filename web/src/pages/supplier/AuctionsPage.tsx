import { Link } from 'react-router'
import { useAuctions } from '../../api/supplier'
import { AuctionList } from '../../components/supplier/AuctionList'
import { PayoutDue } from '../../components/supplier/PayoutDue'
import { ButtonLink, EmptyState, linkClass, Loaded, Notice, Page, Section } from '../../components/ui'
import { useMe } from '../../layouts/AppShell'

/** /supplier: PRODUCT.md S-2. Live first, then coming, then the last 7 days. */
export default function AuctionsPage() {
  const query = useAuctions()
  const { supplier } = useMe()
  return (
    <Page title="Auctions" lead={query.data?.text}>
      {supplier && !supplier.payoutConnected && <PayoutDue />}
      {supplier?.state === 'suspended' && (
        <Notice tone="bad" title="You are suspended" actions={<ButtonLink to="/supplier/profile">Why, and what lifts it</ButtonLink>}>
          You cannot bid or take new orders now. Deliver your accepted orders; you are still paid for them.
        </Notice>
      )}
      <Loaded query={query}>
        {(page) => (
          <div className="space-y-8 lg:space-y-10">
            {page.usage && (
              <Notice tone={page.usage.used >= page.usage.limit ? 'warn' : 'neutral'} actions={page.usage.used >= page.usage.limit && <ButtonLink to="/supplier/money">See Pro</ButtonLink>}>
                You used {page.usage.used} of {page.usage.limit} auctions this month.
                {page.usage.used >= page.usage.limit && ' You can still lower your bids in auctions you are in. A new auction needs Pro.'}
              </Notice>
            )}
            <Section title="Live now" hint="Updates by itself every few seconds.">
              {page.live.length > 0 ? (
                <AuctionList rows={page.live} />
              ) : (
                <EmptyState title="No live auction in your categories and areas">
                  Auctions open by themselves 48 hours before a group closes. Coming ones are below. More areas or categories:{' '}
                  <Link to="/supplier/profile" className={linkClass}>
                    your profile
                  </Link>
                  .
                </EmptyState>
              )}
            </Section>
            {page.coming.length > 0 && (
              <Section title="Coming" hint="Households are still joining. The quantity can grow until the end.">
                <AuctionList rows={page.coming} />
              </Section>
            )}
            {page.ended.length > 0 && (
              <Section title="Ended in the last 7 days">
                <AuctionList rows={page.ended} />
              </Section>
            )}
          </div>
        )}
      </Loaded>
    </Page>
  )
}
