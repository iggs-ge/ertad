import { CategoryTile } from '../../components/drawings'
import { GroupCard, GroupPriceBlock, shopSource, Timeline, Windows } from '../../components/group'
import { Button, ButtonLink, Card, Due, Facts, LinkRow, Page, RowList, Section, StatusText } from '../../components/ui'
import { money } from '../../lib/format'
import { groupPage, groups } from './data'

// How the parts come together. Examples with fixed numbers: the real pages ask the server.

const kit = '/dev/kit/parts'

export function HomeExample() {
  return (
    <Page title="Hello Nino">
      <Due
        title="2 prices to pay by Mon 21 Dec, 20:02"
        deadline="Until Mon 21 Dec, 20:02"
        action={
          <ButtonLink kind="primary" to={kit}>
            Pay or say no
          </ButtonLink>
        }
      >
        Milk and eggs for Sat 26 Dec. No answer means no.
      </Due>
      <RowList across>
        <LinkRow to={kit}>
          <span className="block text-sm text-muted">Next delivery</span>
          <span className="block text-lg font-semibold">Sat 26 Dec, 17–20 at your door</span>
          <span className="block">Potatoes from Kartli Fields. Your code is 482&nbsp;913.</span>
        </LinkRow>
        <LinkRow to={kit}>
          <span className="block text-sm text-muted">Saved in December</span>
          <span className="block text-lg font-semibold">23.35 ₾</span>
        </LinkRow>
      </RowList>
      <Section
        title="Groups in Green Hill"
        actions={
          <ButtonLink kind="plain" to={kit}>
            All groups
          </ButtonLink>
        }
      >
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          {groups.slice(0, 3).map((x) => (
            <GroupCard key={x.code} group={x} action={x.mine === null ? <Button kind="primary">Join</Button> : <Button>Change</Button>} />
          ))}
        </div>
      </Section>
    </Page>
  )
}

export function GroupExample() {
  const { product, comparison, price, shopPrice } = groupPage
  if (!comparison) return null
  return (
    <Page title={product.name} back={{ to: kit, label: 'Groups' }} lead={product.accept} actions={<Button icon="share">Share</Button>}>
      <div className="grid gap-x-12 gap-y-8 lg:grid-cols-[minmax(0,3fr)_minmax(0,2fr)]">
        <div className="space-y-8 lg:space-y-10">
          <Card className="overflow-hidden">
            <div className="space-y-3 p-4 sm:p-6">
              <div className="flex items-start justify-between gap-4">
                <GroupPriceBlock price={price} unit={product.unit} shopPrice={shopPrice} comparison={comparison} />
                <CategoryTile category={product.category} className="size-16 sm:size-20" />
              </div>
              <p className="text-[15px] text-muted">Never above 1.60 ₾ per kg. {groupPage.deliveryText}.</p>
              <div className="space-y-1.5 border-t border-line pt-4">
                <p className="text-lg font-semibold">You want 10 kg</p>
                <StatusText
                  status={{
                    tone: 'neutral',
                    text: 'You are not bound. The auction ends Sun 20 Dec, 20:00 (a little later if bids come at the end). Then you have 24 hours to pay. Without paying we buy nothing for you.',
                  }}
                />
                <div className="flex gap-2 pt-2">
                  <Button kind="primary" className="max-sm:flex-1">
                    Change amount
                  </Button>
                  <Button className="max-sm:flex-1">Leave</Button>
                </div>
              </div>
            </div>
            <Windows households={groupPage.households} mine>
              <span className="text-on-wall-soft">120 kg together</span>
            </Windows>
          </Card>
        </div>
        <div className="space-y-8 lg:space-y-10">
          <Section title="Compared with the shop">
            <Facts
              items={[
                { label: 'Shop price', value: `${money(comparison.price)} per kg` },
                { label: 'Seen', value: shopSource(comparison) },
                { label: 'You save', value: `${money(comparison.forAmount ?? 0)} on your 10 kg` },
              ]}
            />
          </Section>
          <Section title="What happens when">
            <Timeline steps={groupPage.timeline} />
          </Section>
        </div>
      </div>
    </Page>
  )
}
