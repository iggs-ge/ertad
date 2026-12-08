import { useState, type FormEvent } from 'react'
import { useProducts, useSaveSeason, useSeasons } from '../../api/admin'
import type { SeasonInput, SeasonRow, SeasonRule } from '../../api/types'
import { Checkbox, fieldError, Segmented, TextField } from '../../components/forms'
import { useToast } from '../../components/toast'
import { Actions, Button, Dialog, EmptyState, linkClass, Loaded, Page, RowList, rowClass, Tag } from '../../components/ui'
import { count } from '../../components/work'
import { day } from '../../lib/format'

/**
 * /admin/seasons: PRODUCT.md A-9, TECHNICAL 16. A seasonal event has a name, its products and a yearly rule: fixed dates ("09-01" to
 * "11-30") or days from Orthodox Easter ("-14" to "0"), which the server computes. Events open and close every year by themselves.
 */
export default function SeasonsPage() {
  const query = useSeasons()
  const [open, setOpen] = useState<SeasonRow | 'new' | null>(null)
  return (
    <Page
      title="Seasons"
      lead="Seasonal products take wishes only inside their event. Outside it a wish waits, and when the event ends households are asked to keep theirs for next year."
      actions={
        <Button kind="primary" icon="plus" onClick={() => setOpen('new')}>
          New season
        </Button>
      }
    >
      <Loaded query={query}>
        {(rows) =>
          rows.length > 0 ? (
            <RowList>
              {rows.map((x) => (
                <li key={x.id} className={`flex flex-wrap items-start justify-between gap-x-4 gap-y-2 ${rowClass}`}>
                  <div className="min-w-0 space-y-1">
                    <p className="flex flex-wrap items-center gap-2">
                      <button type="button" className={`text-left text-[17px] font-semibold ${linkClass}`} onClick={() => setOpen(x)}>
                        {x.name}
                      </button>
                      <Tag tone={x.open ? 'good' : 'neutral'}>{x.open ? 'Open now' : 'Closed'}</Tag>
                    </p>
                    <p className="text-[15px] tabular-nums">
                      This year {day(x.thisYear.from)} to {day(x.thisYear.to)}
                      <span className="block text-muted">{ruleText(x)}</span>
                    </p>
                    <p className="text-sm text-muted">
                      {count(x.productIds.length, 'product')}
                      {x.waitingWishes > 0 && ` · ${count(x.waitingWishes, 'wish', 'wishes')} waiting for it to open`}
                    </p>
                  </div>
                </li>
              ))}
            </RowList>
          ) : (
            <EmptyState title="No seasons yet">Add one for products that sell only part of the year, such as firewood or a feast.</EmptyState>
          )
        }
      </Loaded>
      {open && <SeasonDialog row={open === 'new' ? null : open} onClose={() => setOpen(null)} />}
    </Page>
  )
}

const offsetText = (x: string) => {
  const n = Number(x)
  return n === 0 ? 'Easter' : `${count(Math.abs(n), 'day')} ${n < 0 ? 'before' : 'after'} Easter`
}
const ruleText = (x: SeasonInput) => (x.rule === 'easter' ? `${offsetText(x.from)} to ${offsetText(x.to)}, every year` : `${x.from} to ${x.to} (month-day), every year`)

const blank: SeasonInput = { name: '', rule: 'fixed', from: '09-01', to: '11-30', productIds: [] }
const fixedOk = (x: string) => /^(0[1-9]|1[0-2])-(0[1-9]|[12]\d|3[01])$/.test(x)
const offsetOk = (x: string) => /^[+-]?\d{1,3}$/.test(x.trim())

function SeasonDialog({ row, onClose }: { row: SeasonRow | null; onClose: () => void }) {
  const save = useSaveSeason()
  const toast = useToast()
  const products = useProducts().data ?? []
  const [form, setForm] = useState<SeasonInput>(row ?? blank)
  const set = (part: Partial<SeasonInput>) => setForm({ ...form, ...part })
  const check = form.rule === 'fixed' ? (x: string) => (fixedOk(x) ? '' : 'As MM-DD, for example 09-01.') : (x: string) => (offsetOk(x) ? '' : 'Days from Easter, for example -14 or 0.')
  const orderProblem = form.rule === 'easter' && offsetOk(form.from) && offsetOk(form.to) && Number(form.from) > Number(form.to) ? 'The end must not be before the start.' : undefined
  const ready = form.name.trim() !== '' && check(form.from) === '' && check(form.to) === '' && !orderProblem

  function submit(e: FormEvent) {
    e.preventDefault()
    if (!ready) return
    save.mutate(
      { id: row?.id ?? null, ...form, name: form.name.trim(), from: form.from.trim(), to: form.to.trim() },
      {
        onSuccess: () => {
          toast({ text: `${form.name.trim()} saved` })
          onClose()
        },
      },
    )
  }

  return (
    <Dialog title={row ? row.name : 'New season'} onClose={onClose}>
      <form onSubmit={submit} className="space-y-4">
        <TextField label="Name" required maxLength={60} value={form.name} onChange={(x) => set({ name: x })} error={fieldError(save.error, 'name')} />
        <Segmented<SeasonRule>
          label="Yearly rule"
          showLabel
          value={form.rule}
          onChange={(rule) => set(rule === 'fixed' ? { rule, from: '09-01', to: '11-30' } : { rule, from: '-14', to: '0' })}
          options={[
            { value: 'fixed', label: 'Fixed dates' },
            { value: 'easter', label: 'Around Easter' },
          ]}
        />
        <div className="grid grid-cols-2 gap-3">
          <TextField
            label="From"
            required
            inputMode={form.rule === 'fixed' ? 'numeric' : 'text'}
            value={form.from}
            onChange={(x) => set({ from: x })}
            check={check}
            hint={form.rule === 'fixed' ? 'MM-DD' : 'Days from Orthodox Easter'}
            error={fieldError(save.error, 'from')}
          />
          <TextField
            label="To"
            required
            inputMode={form.rule === 'fixed' ? 'numeric' : 'text'}
            value={form.to}
            onChange={(x) => set({ to: x })}
            check={check}
            hint={form.rule === 'fixed' ? 'MM-DD, may be in the next year' : 'Days from Orthodox Easter'}
            error={fieldError(save.error, 'to') ?? orderProblem}
          />
        </div>
        <fieldset>
          <legend className="mb-1 text-[15px] font-medium">Products</legend>
          <p className="mb-1 text-sm text-muted">A product belongs to one season at most; choosing it here moves it.</p>
          <div className="grid max-h-64 overflow-y-auto sm:grid-cols-2">
            {products.map((p) => (
              <Checkbox
                key={p.id}
                checked={form.productIds.includes(p.id)}
                onChange={(on) => set({ productIds: on ? [...form.productIds, p.id] : form.productIds.filter((x) => x !== p.id) })}
              >
                {p.name}
              </Checkbox>
            ))}
          </div>
          {fieldError(save.error, 'productIds') && <p className="text-sm text-bad">{fieldError(save.error, 'productIds')}</p>}
        </fieldset>
        <Actions error={save.error}>
          <Button type="submit" kind="primary" busy={save.isPending} disabled={!ready}>
            {row ? 'Save the season' : 'Add the season'}
          </Button>
          <Button onClick={onClose}>Back</Button>
        </Actions>
      </form>
    </Dialog>
  )
}
