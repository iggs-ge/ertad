import { useState, type ReactNode } from 'react'
import { useLocation, useNavigate, useParams } from 'react-router'
import {
  useCancelSubscription,
  useChangeSubscription,
  useEffectOf,
  usePause,
  useResume,
  useSkip,
  useSkipDay,
  useStartAgain,
  useSubscription,
  useUnskip,
  useUnskipDay,
} from '../../api/member'
import type { Day, Effect, SubscriptionPage as Subscription } from '../../api/types'
import { ProductTile } from '../../components/drawings'
import { fieldError, Segmented, TextField } from '../../components/forms'
import { ItemsEditor, itemInputs, type Item } from '../../components/member/ItemsEditor'
import { useDebounced } from '../../components/member/useDebounced'
import { WishGroups } from '../../components/member/WishGroups'
import { ActionError, Actions, Button, Dialog, ErrorState, Loaded, Notice, Page, RowList, rowClass, Section, Skeleton, StatusText, Tag } from '../../components/ui'
import { useMe } from '../../layouts/AppShell'
import { amount, day, money, time, unitName } from '../../lib/format'
import { howOftenName, subscriptionState } from '../../lib/labels'

interface Result {
  text: string | null
  /** Everything was skipped for this day, and can be undone together. */
  skippedDay?: Day
}
type OnResult = (next: Subscription) => void
type Asking = { what: 'skip'; day: Day } | { what: 'pause' } | { what: 'cancel' }

/** /subscriptions/:id: PRODUCT.md M-7.7, M-7.8, 7.6 */
export default function SubscriptionPage() {
  const id = Number(useParams().id)
  const subscription = useSubscription(id)
  const { data } = subscription
  return (
    <Page title={data?.name ?? 'Subscription'} lead={data && howOftenName[data.rhythm]} back={{ to: '/list/subscriptions', label: 'Subscriptions' }} narrow>
      <Loaded query={subscription}>{(page) => <Content key={page.id} page={page} />}</Loaded>
    </Page>
  )
}

function Content({ page }: { page: Subscription }) {
  const started = Boolean((useLocation().state as { started?: boolean } | null)?.started)
  const navigate = useNavigate()
  const [asking, setAsking] = useState<Asking | null>(null)
  const [editing, setEditing] = useState(false)
  // Only the answer of an action has its result in words (M-7.8), and the page asks again at once. So it is kept here until the next action.
  const [result, setResult] = useState<Result | null>(null)
  const onResult = (next: Subscription) => setResult({ text: next.lastEffect })
  const resume = useResume()
  const again = useStartAgain()
  const unskipDay = useUnskipDay()
  const cancelled = page.state === 'cancelled'
  const effect = result?.text
  const skippedDay = result?.skippedDay
  return (
    <div className="space-y-8 lg:space-y-10">
      <div className="space-y-4">
        {page.state !== 'active' && <Tag tone={subscriptionState[page.state].tone}>{subscriptionState[page.state].label}</Tag>}
        <StatusText status={page.status} />
        <div role="status" className="empty:hidden">
          {(effect || (started && !result)) && (
            <Notice
              tone="good"
              title={!effect ? `${page.name} has started` : undefined}
              actions={
                skippedDay && (
                  <Button busy={unskipDay.isPending} onClick={() => unskipDay.mutate(skippedDay, { onSuccess: ({ text }) => setResult({ text }) })}>
                    Undo for the subscriptions
                  </Button>
                )
              }
            >
              {effect ?? 'You can change, skip, pause or cancel it here.'}
            </Notice>
          )}
        </div>
        <ActionError error={unskipDay.error ?? resume.error ?? again.error} />
        <div className="flex flex-wrap gap-2">
          {page.state === 'active' && (
            <Button icon="pause" onClick={() => setAsking({ what: 'pause' })}>
              Pause
            </Button>
          )}
          {page.state === 'paused' && (
            <Button kind="primary" busy={resume.isPending} onClick={() => resume.mutate(page.id, { onSuccess: onResult })}>
              Go on now
            </Button>
          )}
          {cancelled ? (
            <Button kind="primary" busy={again.isPending} onClick={() => again.mutate(page.id, { onSuccess: (next) => void navigate(`/subscriptions/${next.id}`, { state: { started: true } }) })}>
              Start again
            </Button>
          ) : (
            <Button onClick={() => setAsking({ what: 'cancel' })}>Cancel the subscription</Button>
          )}
        </div>
      </div>

      {page.days.length > 0 && (
          <Section title="Next deliveries">
            <RowList>
              {page.days.map((x) => (
                <li key={x.day} className={`space-y-4 ${rowClass}`}>
                  <DeliveryDay id={page.id} value={x} onResult={onResult} onSkip={() => setAsking({ what: 'skip', day: x.day })} />
                </li>
              ))}
            </RowList>
          </Section>
      )}

      {editing ? (
        <EditItems page={page} onResult={onResult} onDone={() => setEditing(false)} />
      ) : (
        <Section
          title={cancelled ? 'What was on the list' : 'What comes each time'}
          hint={page.about > 0 ? `About ${money(page.about)} at normal shop prices.` : undefined}
          actions={
            !cancelled && (
              <Button icon="edit" onClick={() => setEditing(true)}>
                Change
              </Button>
            )
          }
        >
          {page.items.length > 0 ? (
            <RowList>
              {page.items.map(({ product, ...x }) => (
                <li key={product.id} className={`flex items-center gap-3 ${rowClass}`}>
                  <ProductTile product={product} className="size-11" />
                  <div className="min-w-0 flex-1">
                    <p className="font-semibold wrap-anywhere">{product.name}</p>
                    <p className="text-[15px] text-muted">
                      {x.autoBuy && x.maxPrice !== null
                        ? `Automatic at ${money(x.maxPrice)} per ${unitName(1, product.unit)} or less`
                        : x.maxPrice !== null
                          ? `We ask you. Your highest price is ${money(x.maxPrice)} per ${unitName(1, product.unit)}`
                          : 'We ask you'}
                    </p>
                  </div>
                  <p className="font-semibold whitespace-nowrap">{amount(x.amount, product.unit)}</p>
                </li>
              ))}
            </RowList>
          ) : (
            <p className="text-muted">The list is empty. Add a product, or cancel the subscription.</p>
          )}
        </Section>
      )}

      {asking?.what === 'skip' && <SkipDialog page={page} skip={asking.day} onSkippedDay={setResult} onResult={onResult} onClose={() => setAsking(null)} />}
      {asking?.what === 'pause' && <PauseDialog page={page} onResult={onResult} onClose={() => setAsking(null)} />}
      {asking?.what === 'cancel' && <CancelDialog page={page} onResult={onResult} onClose={() => setAsking(null)} />}
    </div>
  )
}

function DeliveryDay({ id, value, onResult, onSkip }: { id: number; value: Subscription['days'][number]; onResult: OnResult; onSkip: () => void }) {
  const unskip = useUnskip()
  // A deadline that has passed is not offered any more (DESIGN.md 6).
  const { now } = useMe()
  const open = (until: string) => Date.parse(now) < Date.parse(until)
  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-x-4 gap-y-2">
        <div className="min-w-0">
          <h3 className="text-lg leading-snug font-semibold">
            {day(value.day)}
            {value.skipped && <span className="font-normal text-muted">, skipped</span>}
          </h3>
          {!value.skipped && (
            <p className="text-[15px] text-muted">
              {open(value.changeBy) ? `Change by ${time(value.changeBy)}.` : 'It cannot be changed any more.'}
              {value.sayNoUntil && open(value.sayNoUntil) && ` Say no until ${time(value.sayNoUntil)}.`}
            </p>
          )}
        </div>
        {value.canSkip && (
          <Button icon="skip" onClick={onSkip}>
            Skip<span className="sr-only"> {day(value.day)}</span>
          </Button>
        )}
        {value.canUnskip && (
          <Button busy={unskip.isPending} onClick={() => unskip.mutate({ id, day: value.day }, { onSuccess: onResult })}>
            Undo the skip<span className="sr-only"> of {day(value.day)}</span>
          </Button>
        )}
      </div>
      <ActionError error={unskip.error} />
      {value.unavailable.map((x) => (
        <p key={x} className="text-[15px] text-warn">
          {x}
        </p>
      ))}
      {value.wishes.length > 0 && <WishGroups wishes={value.wishes} inSubscription />}
    </>
  )
}

/** What a step would do, in the words of the server, before it is done. */
function EffectText({ effect }: { effect: Effect }) {
  return (
    <div className="space-y-3">
      <p className="text-muted">If you do this:</p>
      <p>{effect.text}</p>
      {effect.stays.length > 0 && <Names title="This stays" names={effect.stays} />}
    </div>
  )
}

const Names = ({ title, names }: { title: string; names: string[] }) => (
  <div>
    <p className="font-medium">{title}</p>
    <ul className="list-disc pl-5">
      {names.map((x) => (
        <li key={x}>{x}</li>
      ))}
    </ul>
  </div>
)

function EffectDialog({ title, query, onClose, children }: { title: string; query: ReturnType<typeof useEffectOf>; onClose: () => void; children: (effect: Effect) => ReactNode }) {
  return (
    <Dialog title={title} onClose={onClose}>
      {query.data ? children(query.data) : query.isError ? <ErrorState error={query.error} onRetry={() => void query.refetch()} /> : <Skeleton rows={1} />}
    </Dialog>
  )
}

function SkipDialog({
  page,
  skip: when,
  onSkippedDay,
  onResult,
  onClose,
}: {
  page: Subscription
  skip: Day
  onSkippedDay: (result: Result) => void
  onResult: OnResult
  onClose: () => void
}) {
  const effect = useEffectOf(page.id, { action: 'skip', day: when })
  const skip = useSkip()
  const skipDay = useSkipDay()
  return (
    <EffectDialog title={`Skip ${page.name} on ${day(when)}?`} query={effect} onClose={onClose}>
      {(x) => (
        <>
          <EffectText effect={x} />
          <Actions error={skip.error ?? skipDay.error}>
            <Button
              kind="primary"
              busy={skip.isPending}
              disabled={skipDay.isPending}
              onClick={() =>
                skip.mutate(
                  { id: page.id, day: when },
                  {
                    onSuccess: (next) => {
                      onResult(next)
                      onClose()
                    },
                  },
                )
              }
            >
              Skip {page.name}
            </Button>
            {x.canSkipDay && (
              <Button
                busy={skipDay.isPending}
                disabled={skip.isPending}
                onClick={() =>
                  skipDay.mutate(when, {
                    onSuccess: ({ text }) => {
                      onSkippedDay({ text, skippedDay: when })
                      onClose()
                    },
                  })
                }
              >
                Skip everything for this day
              </Button>
            )}
            <Button onClick={onClose}>Back</Button>
          </Actions>
        </>
      )}
    </EffectDialog>
  )
}

function PauseDialog({ page, onResult, onClose }: { page: Subscription; onResult: OnResult; onClose: () => void }) {
  const { today } = useMe()
  const pause = usePause()
  const [until, setUntil] = useState<'open' | 'date'>('open')
  const [date, setDate] = useState('')
  const effect = useEffectOf(page.id, { action: 'pause' })
  // With a date it goes on by itself, so the server says something else.
  const dated = useEffectOf(page.id, until === 'date' && date > today ? { action: 'pause', day: date } : null)
  return (
    <EffectDialog title={`Pause ${page.name}?`} query={effect} onClose={onClose}>
      {(x) => (
        <form
          onSubmit={(e) => {
            e.preventDefault()
            pause.mutate(
              { id: page.id, until: until === 'date' ? date : null },
              {
                onSuccess: (next) => {
                  onResult(next)
                  onClose()
                },
              },
            )
          }}
        >
          <div className="space-y-5">
            <Segmented
              label="How long"
              showLabel
              value={until}
              onChange={setUntil}
              options={[
                { value: 'open', label: 'Until I go on' },
                { value: 'date', label: 'Until a date' },
              ]}
            />
            {until === 'date' && (
              <TextField
                label="Goes on from"
                type="date"
                required
                min={today}
                value={date}
                onChange={setDate}
                check={(value) => (value > today ? '' : 'Please choose a day after today.')}
                error={fieldError(pause.error, 'until')}
              />
            )}
            <div aria-live="polite" className="empty:hidden">
              {until === 'open' ? <EffectText effect={x} /> : dated.data && <EffectText effect={dated.data} />}
            </div>
          </div>
          <Actions error={pause.error}>
            <Button type="submit" kind="primary" busy={pause.isPending}>
              Pause {page.name}
            </Button>
            <Button onClick={onClose}>Back</Button>
          </Actions>
        </form>
      )}
    </EffectDialog>
  )
}

function CancelDialog({ page, onResult, onClose }: { page: Subscription; onResult: OnResult; onClose: () => void }) {
  const effect = useEffectOf(page.id, { action: 'cancel' })
  const cancel = useCancelSubscription()
  return (
    <EffectDialog title={`Cancel ${page.name}?`} query={effect} onClose={onClose}>
      {(x) => (
        <>
          <EffectText effect={x} />
          <Actions error={cancel.error}>
            <Button
              kind="danger"
              busy={cancel.isPending}
              onClick={() =>
                cancel.mutate(page.id, {
                  onSuccess: (next) => {
                    onResult(next)
                    onClose()
                  },
                })
              }
            >
              Cancel {page.name}
            </Button>
            <Button onClick={onClose}>Back</Button>
          </Actions>
        </>
      )}
    </EffectDialog>
  )
}

/** Before saving, the page names the wishes that keep their amount, product or answer (7.6). */
function EditItems({ page, onResult, onDone }: { page: Subscription; onResult: OnResult; onDone: () => void }) {
  const change = useChangeSubscription()
  const [name, setName] = useState(page.name)
  const [items, setItems] = useState<Item[]>(page.items)
  const inputs = itemInputs(items)
  const complete = inputs.length === items.length && items.every((x) => !x.autoBuy || x.maxPrice !== null)
  const isChanged = JSON.stringify(inputs) !== JSON.stringify(itemInputs(page.items))
  const asked = useDebounced(isChanged && complete ? JSON.stringify(inputs) : null, 400)
  const effect = useEffectOf(page.id, asked === null ? null : { action: 'change', items: JSON.parse(asked) })
  return (
    <Section title="Change the list">
      <form
        className="space-y-5"
        onSubmit={(e) => {
          e.preventDefault()
          change.mutate(
            { id: page.id, name: name.trim(), items: inputs },
            {
              onSuccess: (next) => {
                onResult(next)
                onDone()
              },
            },
          )
        }}
      >
        {!page.isOwnList && (
          <div className="max-w-sm">
            <TextField label="Name" required maxLength={80} value={name} onChange={setName} error={fieldError(change.error, 'name')} />
          </div>
        )}
        <ItemsEditor items={items} onChange={setItems} limits="all" error={(i, field) => fieldError(change.error, `items[${i}].${field}`)} />
        <div aria-live="polite">
          {asked !== null && effect.data && (
            <Notice title="What this does">
              <EffectText effect={effect.data} />
            </Notice>
          )}
        </div>
        <Actions error={change.error}>
          <Button type="submit" kind="primary" busy={change.isPending} disabled={items.length === 0}>
            Save the list
          </Button>
          <Button onClick={onDone}>Back</Button>
        </Actions>
        {items.length === 0 && <p className="text-muted">A list needs at least one product. To stop it, cancel the subscription.</p>}
      </form>
    </Section>
  )
}
