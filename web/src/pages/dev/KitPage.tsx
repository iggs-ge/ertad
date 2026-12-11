import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { ApiError } from '../../api/client'
import { MonthBars, NameBars } from '../../components/charts'
import { CategoryTile, ProductTile } from '../../components/drawings'
import { GroupCard, GroupPriceBlock, Timeline, Windows } from '../../components/group'
import { Icon, ICONS, Logo } from '../../components/icons'
import { CollectCode, CopyField } from '../../components/share'
import { useToast } from '../../components/toast'
import {
  ActionError,
  Button,
  Card,
  ConfirmDialog,
  Dialog,
  Due,
  EmptyState,
  ErrorState,
  Facts,
  LinkRow,
  Notice,
  Page,
  RowList,
  Section,
  Skeleton,
  StatusText,
  Sum,
  Tag,
} from '../../components/ui'
import { MemberShell } from '../../layouts/MemberShell'
import { AdminShell } from '../../layouts/AdminShell'
import { CATEGORIES, categoryName } from '../../lib/labels'
import { admin, groupPage, groups, months, nino, visitor } from './data'
import { FormParts, JoinForm } from './FormParts'
import { GroupExample, HomeExample } from './screens'
import { Version5Parts } from './Version5'

/** Only in development: every shared component, and how they come together on the key screens. */
export default function KitPage() {
  const { view = 'parts' } = useParams()
  const nav = (
    <p className="mb-6 flex flex-wrap gap-x-4 gap-y-1 text-sm text-muted">
      {['parts', 'home', 'group', 'admin shell'].map((x) => (
        <Link
          key={x}
          to={`/dev/kit/${x}`}
          aria-current={x === view ? 'page' : undefined}
          className="inline-flex min-h-11 items-center underline underline-offset-4 aria-[current=page]:font-semibold aria-[current=page]:text-ink"
        >
          {x}
        </Link>
      ))}
    </p>
  )
  if (view === 'admin shell') {
    return (
      <AdminShell session={admin}>
        {nav}
        <Page title="Overview">
          <p>The admin shell around a page.</p>
        </Page>
      </AdminShell>
    )
  }
  return (
    <MemberShell session={view === 'parts' ? visitor : nino}>
      {nav}
      {view === 'home' && <HomeExample />}
      {view === 'group' && <GroupExample />}
      {view === 'parts' && <Parts />}
    </MemberShell>
  )
}

const closed = new ApiError(409, {
  status: 409,
  title: 'Conflict',
  detail: 'This group closed on Sun 20 Dec, 20:00. You cannot join any more.',
  code: 'groupClosed',
  errors: null,
  retryAt: null,
  wish: null,
})

const colours =
  'canvas surface well ink muted line edge wall wall-more accent accent-soft lamp good good-soft warn warn-soft bad bad-soft'.split(' ')

function Parts() {
  const toast = useToast()
  const [dialog, setDialog] = useState<'join' | 'leave' | null>(null)
  const [month, setMonth] = useState('2026-12')
  return (
    <Page title="The parts of Ertad" lead="What the pages are made of. Rules and reasons are in DESIGN.md.">
      <Section title="Colour">
        <div className="grid grid-cols-3 gap-3 sm:grid-cols-6 lg:grid-cols-9">
          {colours.map((x) => (
            <div key={x} className="text-sm">
              <div className="h-12 rounded-lg border border-line" style={{ background: `var(--color-${x})` }} />
              {x}
            </div>
          ))}
        </div>
      </Section>

      <Section title="Type">
        <div className="space-y-2">
          <p className="text-[2.5rem] leading-none font-semibold tracking-[-0.015em]">1.31 ₾</p>
          <p className="text-[1.625rem] leading-tight font-semibold tracking-[-0.015em] lg:text-[2rem]">Page title, one per page</p>
          <p className="text-xl font-semibold">Section title</p>
          <p className="text-lg font-semibold">Name of a thing in a card</p>
          <p className="max-w-[65ch]">Body text. Ten households want potatoes, so ten households ask for one price. ათი ოჯახი ერთად ყიდულობს კარტოფილს.</p>
          <p className="text-sm text-muted">Small print: sources, hints, labels of numbers.</p>
        </div>
      </Section>

      <Section title="Buttons">
        <div className="flex flex-wrap items-center gap-3">
          <Button kind="primary">Join for 10 kg</Button>
          <Button icon="share">Share</Button>
          <Button kind="danger">Leave the group</Button>
          <Button kind="plain">Change</Button>
          <Button kind="primary" busy>
            Joining
          </Button>
          <Button disabled>Not possible now</Button>
          <Button onClick={() => toast({ text: 'Cleaning is skipped on Sat 26 Dec.', action: { label: 'Undo', run: () => {} } })}>Show a toast</Button>
          <Button onClick={() => setDialog('join')}>Open a form</Button>
          <Button onClick={() => setDialog('leave')}>Ask to confirm</Button>
        </div>
      </Section>

      <Section title="Groups" hint="Live with a lower price for more, waiting for the first bid, no price yet, no supplier, final price dearer than the shop.">
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          {groups.map((x) => (
            <GroupCard key={x.code} group={x} action={x.mine === null ? <Button kind="primary">Join</Button> : <Button>Change</Button>} />
          ))}
        </div>
      </Section>

      <div className="grid gap-x-10 gap-y-8 lg:grid-cols-2">
        <Section title="Price">
          <div className="space-y-6">
            {groups.map((x) => (
              <GroupPriceBlock key={x.code} price={x.price} unit={x.product.unit} shopPrice={x.shopPrice} comparison={x.comparison} />
            ))}
          </div>
        </Section>
        <Section title="Timeline">
          <Timeline steps={groupPage.timeline.map((x, i) => ({ ...x, done: i < 2 }))} />
        </Section>
        <Section title="Households">
          <div className="space-y-4 *:overflow-hidden *:rounded-xl">
            <Windows households={14} mine justJoined />
            <Windows households={74}>740 kg together</Windows>
            <Windows households={0}>Be the first</Windows>
          </div>
        </Section>
      </div>

      <Section title="States">
        <div className="space-y-4">
          <div className="flex flex-wrap gap-2">
            <Tag>Waiting</Tag>
            <Tag tone="good">Ordered</Tag>
            <Tag tone="warn">Asked</Tag>
            <Tag tone="bad">Stopped</Tag>
          </div>
          <div className="max-w-2xl space-y-3">
            <StatusText
              status={{
                tone: 'neutral',
                text: 'You are not bound. The auction ends Sun 20 Dec, 20:00 (a little later if bids come at the end). Then you have a day to pay. Without paying we buy nothing for you.',
              }}
            />
            <StatusText status={{ tone: 'good', text: 'Ordered. 13.10 paid. Kartli Fields brings it on Sat 26 Dec, 17–20.' }} />
            <StatusText status={{ tone: 'warn', text: '1.31 per kg, 13.10 in total. Pay until Mon 21 Dec, 20:02 to say yes. No answer means no.' }} />
            <StatusText status={{ tone: 'bad', text: 'The group stopped: no valid bid. Nothing was taken.' }} />
            <Due title="3 prices to pay by Mon 21 Dec, 20:02" deadline="Until Mon 21 Dec, 20:02" action={<Button kind="primary">Pay or say no</Button>} />
            <Notice>We tell you here in the app. We send no email or SMS.</Notice>
            <Notice tone="warn" title="Kartli Fields was at your door">
              It comes again on Sun 27 Dec, 17–20.
            </Notice>
            <Notice tone="good">2.62 ₾ refunded to your test card for 2 kg of potatoes.</Notice>
            <Notice tone="bad" title="Not collected">
              The money is not refunded. If you were at home, tell us by Tue 29 Dec, 18:10.
            </Notice>
          </div>
          <div className="grid items-start gap-4 lg:grid-cols-3">
            <Skeleton rows={2} />
            <EmptyState title="No open groups in Green Hill" action={<Button kind="primary">Say what you want</Button>}>
              Write what you need. The first wish opens a group, and neighbours can join it.
            </EmptyState>
            <ErrorState error={new TypeError()} onRetry={() => {}} />
          </div>
          <ActionError error={closed} />
        </div>
      </Section>

      <FormParts />

      <div className="grid gap-x-10 gap-y-8 lg:grid-cols-2">
        <Section title="Saved each month">
          <MonthBars label="Saved" months={months} chosen={month} onChoose={setMonth} />
        </Section>
        <Section title="Saved by category">
          <NameBars
            items={[
              { name: 'Fresh fruit and vegetables', value: 92.4, text: '92.40 ₾' },
              { name: 'Dairy and breakfast', value: 61.15, text: '61.15 ₾' },
              { name: 'Cleaning', value: 18.3, text: '18.30 ₾' },
              { name: 'Pets', value: -6.2, text: '−6.20 ₾' },
            ]}
          />
        </Section>
        <Section title="An order">
          <div className="space-y-4">
            <CollectCode code="482913" />
            <Card>
              <Sum
                lines={[
                  { label: 'Potatoes, 10 kg', value: '13.10 ₾' },
                  { label: 'Refund, 2 kg', value: '−2.62 ₾' },
                ]}
                total={{ label: 'Paid', value: '10.48 ₾' }}
              />
            </Card>
            <Facts
              items={[
                { label: 'Where', value: 'Kartli Fields shop, 5 Market Street' },
                { label: 'Collect by', value: 'Mon 28 Dec, 19:00' },
              ]}
            />
          </div>
        </Section>
        <Section title="Rows and links">
          <div className="space-y-4">
            <RowList>
              {groups.slice(0, 3).map((x) => (
                <LinkRow key={x.code} to="/dev/kit/parts">
                  <span className="flex items-center gap-3">
                    <ProductTile product={x.product} className="size-11" />
                    <span className="min-w-0">
                      <span className="block font-medium">{x.product.name}</span>
                      <span className="block text-sm text-muted">Delivery Sat 26 Dec</span>
                    </span>
                  </span>
                </LinkRow>
              ))}
            </RowList>
            <CopyField label="Link of this group" value="http://127.0.0.1:5090/g/potatoes" />
          </div>
        </Section>
      </div>

      <Section title="Drawings">
        <ul className="flex flex-wrap gap-5">
          {CATEGORIES.map((x) => (
            <li key={x} className="w-28 text-sm">
              <CategoryTile category={x} className="mb-1.5 size-28" />
              {categoryName[x]}
            </li>
          ))}
        </ul>
      </Section>

      <Section title="Icons">
        <ul className="grid grid-cols-4 gap-3 text-center text-sm text-muted sm:grid-cols-8 lg:grid-cols-12">
          {ICONS.map((x) => (
            <li key={x} className="grid justify-items-center gap-1">
              <Icon name={x} className="size-6 text-ink" />
              {x}
            </li>
          ))}
        </ul>
        <div className="mt-6 inline-flex max-w-full flex-wrap items-end gap-6 rounded-xl bg-wall p-6 text-on-wall">
          <Logo className="text-5xl" />
          <Logo className="text-2xl" />
          <Logo className="text-base" />
        </div>
      </Section>

      {dialog === 'join' && (
        <Dialog title="Join potatoes" onClose={() => setDialog(null)}>
          <JoinForm onClose={() => setDialog(null)} />
        </Dialog>
      )}
      {dialog === 'leave' && (
        <ConfirmDialog
          title="Leave this group?"
          confirm="Leave the group"
          danger
          busy={false}
          error={null}
          onConfirm={() => setDialog(null)}
          onClose={() => setDialog(null)}
        >
          <p>Your 10 kg leave the group. You owe nothing, and you can join again until Sun 20 Dec, 20:00.</p>
        </ConfirmDialog>
      )}
      <Version5Parts />
    </Page>
  )
}
