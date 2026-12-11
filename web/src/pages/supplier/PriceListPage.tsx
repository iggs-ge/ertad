import { useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import { useAreas } from '../../api/account'
import { useDeleteRow, useOwnProfile, usePriceList, useSaveRow, useSwitchRow } from '../../api/supplier'
import type { PriceListPage as List, PriceRow, PriceRowInput, SupplierOwnProfile } from '../../api/types'
import { Checkbox, fieldError, MoneyField, NumberField, Segmented, SelectField, Switch } from '../../components/forms'
import { useToast } from '../../components/toast'
import { ActionError, Actions, Button, ConfirmDialog, Dialog, EmptyState, Facts, linkClass, Loaded, Notice, Page, Tag } from '../../components/ui'
import { ServiceWindows, windowsReady, type WindowDraft } from '../../components/supplier/ServiceWindows'
import { amount, money, slot, unitName } from '../../lib/format'

/**
 * /supplier/price-list: PRODUCT.md S-8, standing bids. A row bids by itself in each auction of its product and areas, and lowers each time
 * it is outbid, never below its limit. The limit is shown only here, to this supplier, never anywhere else.
 */
export default function PriceListPage() {
  const query = usePriceList()
  const [editing, setEditing] = useState<PriceRow | 'new' | null>(null)
  return (
    <Page
      title="Price list"
      lead={query.data?.text}
      actions={
        <Button kind="primary" icon="plus" onClick={() => setEditing('new')}>
          Add a row
        </Button>
      }
    >
      <Loaded query={query}>
        {(list) => (
          <>
            {list.rows.length === 0 ? (
              <EmptyState title="No rows yet" action={<Button onClick={() => setEditing('new')}>Add a row</Button>}>
                A row bids for you in every auction of its product and areas, down to your limit. You do not have to open the app each week.
              </EmptyState>
            ) : (
              <ul className="grid gap-3 lg:grid-cols-2">
                {list.rows.map((x) => (
                  <li key={x.id}>
                    <Row row={x} onEdit={() => setEditing(x)} />
                  </li>
                ))}
              </ul>
            )}
            {editing && <RowDialog list={list} row={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
          </>
        )}
      </Loaded>
    </Page>
  )
}

const dayText: Record<PriceRowInput['dayOffset'], string> = {
  0: 'On the delivery day',
  1: 'The day before',
  2: 'Two days before',
}
const windowDayText: Record<PriceRowInput['dayOffset'], string> = { 0: 'Day D', 1: 'D − 1', 2: 'D − 2' }
/** "D − 1, 10:00–14:00, 6 visits; D, 10:00–14:00, 6 visits" */
const windowsText = (windows: NonNullable<PriceRowInput['windows']>) => windows.map((w) => `${windowDayText[w.dayOffset]}, ${slot(w)}, ${w.visits} visits`).join('; ')

function Row({ row, onEdit }: { row: PriceRow; onEdit: () => void }) {
  const unit = row.product.unit
  const switchRow = useSwitchRow()
  const remove = useDeleteRow()
  const toast = useToast()
  const [removing, setRemoving] = useState(false)
  const ways = [row.door && `To the door${row.doorWindow ? `, ${slot(row.doorWindow)}` : ''}`, row.pickupPointId !== null && 'At my pickup point'].filter(Boolean).join('; ')
  return (
    <div className="space-y-3 rounded-xl border border-line bg-surface p-4 sm:p-5">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="min-w-0">
          <p className="text-lg font-semibold wrap-anywhere">{row.product.name}</p>
          <p className="text-sm text-muted">{row.areaNames.join(', ')}</p>
        </div>
        <Switch checked={row.on} disabled={switchRow.isPending} onChange={(on) => switchRow.mutate({ id: row.id, on }, { onSuccess: () => toast({ text: on ? `${row.product.name}: bids by itself again` : `${row.product.name}: bids no more; its bids stay` }) })}>
          {row.on ? 'On' : 'Off'}
        </Switch>
      </div>
      <Facts
        items={[
          { label: 'My limit', value: `${money(row.limit)} per ${unitName(1, unit)}` },
          ...(row.windows
            ? [{ label: 'Visit windows', value: windowsText(row.windows) }]
            : [
                { label: 'Delivery', value: dayText[row.dayOffset] },
                { label: 'Ways', value: ways },
              ]),
          ...(row.minimum !== null ? [{ label: 'Minimum', value: amount(row.minimum, unit) }] : []),
        ]}
      />
      {row.note && <Notice tone="warn">{row.note}</Notice>}
      {row.live.length > 0 && (
        <div>
          <p className="text-sm font-medium">Live now</p>
          <ul className="mt-1 space-y-1 text-[15px]">
            {row.live.map((l) => (
              <li key={l.groupId} className="flex flex-wrap items-center gap-x-3 gap-y-1">
                <Link to={`/supplier/auctions/${l.groupId}`} className={`inline-flex min-h-11 items-center ${linkClass}`}>
                  {l.areaName}
                </Link>
                <span className="tabular-nums">
                  {l.myPrice === null ? 'No bid of this row' : `Your price ${money(l.myPrice)}`}
                  {l.lowest !== null && `, lowest ${money(l.lowest)}`}
                </span>
                {l.myPrice !== null && (l.leading ? <Tag tone="good">You lead</Tag> : <Tag tone="warn">Outbid</Tag>)}
              </li>
            ))}
          </ul>
        </div>
      )}
      <div className="flex flex-wrap gap-2">
        <Button onClick={onEdit}>Change</Button>
        <Button kind="plain" onClick={() => setRemoving(true)}>
          Remove
        </Button>
      </div>
      <ActionError error={switchRow.error} />
      {removing && (
        <ConfirmDialog
          title={`Remove the row of ${row.product.name}?`}
          confirm="Remove the row"
          danger
          busy={remove.isPending}
          error={remove.error}
          onClose={() => setRemoving(false)}
          onConfirm={() => remove.mutate(row.id, { onSuccess: () => setRemoving(false) })}
        >
          <p>It bids no more. Bids it already placed stay and bind like your own.</p>
        </ConfirmDialog>
      )}
    </div>
  )
}

/** S-8.1: product, areas, my limit, way, day, window or point, optional minimum. Areas, door and points are those of the profile. */
function RowDialog({ list, row, onClose }: { list: List; row: PriceRow | null; onClose: () => void }) {
  const profile = useOwnProfile()
  return (
    <Dialog title={row ? `Change the row of ${row.product.name}` : 'Add a row'} wide onClose={onClose}>
      <Loaded query={profile} rows={4}>
        {(p) => <RowForm list={list} row={row} profile={p} onClose={onClose} />}
      </Loaded>
    </Dialog>
  )
}

function RowForm({ list, row, profile, onClose }: { list: List; row: PriceRow | null; profile: SupplierOwnProfile; onClose: () => void }) {
  const save = useSaveRow()
  const toast = useToast()
  const areas = (useAreas().data ?? []).filter((a) => profile.areaIds.includes(a.id))
  const [productId, setProductId] = useState(String(row?.productId ?? ''))
  const [areaIds, setAreaIds] = useState<number[]>(row?.areaIds ?? [])
  const [limit, setLimit] = useState<number | null>(row?.limit ?? null)
  const [door, setDoor] = useState(row?.door ?? false)
  const [pointId, setPointId] = useState(row?.pickupPointId === null || row === null ? '' : String(row.pickupPointId))
  const [dayOffset, setDayOffset] = useState<PriceRowInput['dayOffset'] | null>(row?.dayOffset ?? null)
  const [minimum, setMinimum] = useState<number | null>(row?.minimum ?? null)
  const [windows, setWindows] = useState<WindowDraft[]>(
    row?.windows?.map((w) => ({ day: String(w.dayOffset), from: w.from, to: w.to, visits: w.visits })) ?? [{ day: '1', from: '10:00', to: '14:00', visits: null }],
  )
  const [tried, setTried] = useState(false)
  const product = list.products.find((x) => String(x.id) === productId)
  const service = product?.kind === 'service'
  const points = profile.pickupPoints.filter((x) => x.id !== null)
  const doorAreas = profile.door?.areaIds ?? []

  const missing = !product
    ? 'Choose a product.'
    : areaIds.length === 0
      ? 'Choose at least one area.'
      : limit === null
        ? 'Write your limit.'
        : service
          ? windowsReady(windows)
            ? ''
            : 'Fill in each visit window.'
          : !door && pointId === ''
            ? 'Choose at least one way.'
            : dayOffset === null
              ? 'Choose the delivery day.'
              : ''

  function submit(e: FormEvent) {
    e.preventDefault()
    setTried(true)
    if (missing || !product || limit === null) return
    const rowWindows = service ? windows.map((w) => ({ dayOffset: Number(w.day) as PriceRowInput['dayOffset'], from: w.from, to: w.to, visits: w.visits! })) : null
    save.mutate(
      {
        id: row?.id ?? null,
        productId: product.id,
        areaIds,
        limit,
        door: service ? false : door,
        pickupPointId: service || pointId === '' ? null : Number(pointId),
        dayOffset: rowWindows ? Math.max(...rowWindows.map((w) => w.dayOffset)) as PriceRowInput['dayOffset'] : dayOffset!,
        minimum,
        on: row?.on ?? true,
        windows: rowWindows,
      },
      {
        onSuccess: () => {
          toast({ text: `${product.name}: saved. In a live auction it bids at once.` })
          onClose()
        },
      },
    )
  }

  return (
    <form onSubmit={submit} className="space-y-5">
      <SelectField
        label="Product"
        value={productId}
        onChange={setProductId}
        options={[{ value: '', label: 'Choose a product' }, ...list.products.map((x) => ({ value: String(x.id), label: x.name }))]}
        error={fieldError(save.error, 'productId')}
      />
      <fieldset>
        <legend className="mb-1 text-[15px] font-medium">Areas</legend>
        {areas.map((a) => (
          <Checkbox key={a.id} checked={areaIds.includes(a.id)} onChange={(on) => setAreaIds(on ? [...areaIds, a.id] : areaIds.filter((x) => x !== a.id))}>
            {a.name}
          </Checkbox>
        ))}
        {fieldError(save.error, 'areaIds') && <p className="text-sm text-bad">{fieldError(save.error, 'areaIds')}</p>}
      </fieldset>
      <MoneyField
        label="My limit"
        unit={product?.unit}
        required
        value={limit}
        onChange={setLimit}
        hint="The lowest price this row bids. Nobody else ever sees it. Below the floor of an auction the row does not bid there and says why."
        error={fieldError(save.error, 'limit')}
      />
      {service ? (
        <ServiceWindows days={([2, 1, 0] as const).map((x) => ({ value: String(x), label: windowDayText[x] }))} value={windows} onChange={setWindows} error={save.error} />
      ) : (
        <>
      <fieldset className="space-y-1">
        <legend className="mb-1 text-[15px] font-medium">How you deliver</legend>
        {profile.door && (
          <Checkbox checked={door} onChange={setDoor} hint={`In your usual window ${slot(profile.door.window)}, only in areas you serve to the door.`}>
            To the door
          </Checkbox>
        )}
        {points.length > 0 && (
          <SelectField
            label="Pickup point"
            value={pointId}
            onChange={setPointId}
            options={[{ value: '', label: 'No pickup' }, ...points.map((x) => ({ value: String(x.id), label: `${x.name}, ${x.address}` }))]}
          />
        )}
        {door && areaIds.some((a) => !doorAreas.includes(a)) && <p className="text-sm text-muted">You deliver to the door only in some of these areas; the others need the pickup point.</p>}
        {fieldError(save.error, 'door') && <p className="text-sm text-bad">{fieldError(save.error, 'door')}</p>}
      </fieldset>
      <Segmented
        label="Delivery day"
        showLabel
        value={dayOffset === null ? '' : String(dayOffset)}
        onChange={(x) => setDayOffset(Number(x) as PriceRowInput['dayOffset'])}
        options={([2, 1, 0] as const).map((x) => ({ value: String(x), label: dayText[x] }))}
        error={tried && dayOffset === null ? 'Choose the delivery day.' : undefined}
      />
        </>
      )}
      <NumberField
        label="Minimum to deliver (optional)"
        unit={product?.unit}
        decimals={3}
        min={0.001}
        value={minimum}
        onChange={setMinimum}
        hint="If households pay for less, the row does not bid in that auction."
        error={fieldError(save.error, 'minimum')}
      />
      {list.extraWinText && <Notice title="Extra-win fee">{list.extraWinText}</Notice>}
      <Actions error={save.error}>
        <Button type="submit" kind="primary" busy={save.isPending}>
          Save the row
        </Button>
        <Button onClick={onClose}>Back</Button>
      </Actions>
      {tried && missing && <p className="text-sm text-muted">{missing}</p>}
    </form>
  )
}
