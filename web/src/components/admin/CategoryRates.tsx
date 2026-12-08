import { useState, type FormEvent } from 'react'
import { useCategories, useSaveCategory } from '../../api/admin'
import type { CategoryInput, CategoryKind, CategoryRow, Drawing, GroupsBy } from '../../api/types'
import { money } from '../../lib/format'
import { Checkbox, fieldError, MoneyField, NumberField, Segmented, SelectField, TextField } from '../forms'
import { useToast } from '../toast'
import { Actions, Button, Dialog, Loaded } from '../ui'
import { rate } from '../work'
import { DRAWINGS } from './drawings'

const groupsByText: Record<GroupsBy, string> = { area: 'by area', building: 'by building', street: 'by street' }

/**
 * A-4: categories are data, not code. Each has a name, a kind (goods or service, fixed once a product uses it), a drawing, a commission
 * of 0 to 20 % with a minimum per household order, a new-supplier limit (P-4a), a long lead flag, and for a service how its groups form.
 * A change counts for auctions that open later. While Plus is on a rate may not go below `lowest` (P-18); the server says so.
 */
export function CategoryRates({ commissionOn }: { commissionOn: boolean | null }) {
  const query = useCategories()
  const [open, setOpen] = useState<CategoryRow | 'new' | null>(null)
  return (
    <Loaded query={query} rows={2}>
      {(rows) => (
        <div className="space-y-3">
          {commissionOn === false && <p className="text-warn">Commission is switched off below: no category takes one now.</p>}
          <ul className="divide-y divide-line rounded-xl border border-line bg-surface">
            {rows.map((x) => (
              <li key={x.key} className="flex flex-wrap items-center justify-between gap-x-4 gap-y-2 px-4 py-3 sm:px-5">
                <div className="min-w-0">
                  <p className="font-medium">
                    {x.name}
                    {x.kind === 'service' && <span className="font-normal text-muted"> · service, {groupsByText[x.groupsBy]}</span>}
                  </p>
                  <p className="text-sm text-muted tabular-nums">
                    {x.products} products · {rate(x.commissionPercent)}, at least {money(x.minCommission)} per household order
                    {x.lowest !== null && ` · not below ${rate(x.lowest)} while Plus is on`} · new suppliers up to {money(x.newSupplierLimit)}
                    {x.longLead && ' · long lead'}
                  </p>
                </div>
                <Button kind="plain" icon="edit" onClick={() => setOpen(x)}>
                  Change<span className="sr-only"> {x.name}</span>
                </Button>
              </li>
            ))}
          </ul>
          <Button icon="plus" onClick={() => setOpen('new')}>
            Add a category
          </Button>
          {open && <CategoryDialog row={open === 'new' ? null : open} onClose={() => setOpen(null)} />}
        </div>
      )}
    </Loaded>
  )
}

/** The form: a number may be empty while it is typed. */
type Draft = Omit<CategoryInput, 'commissionPercent' | 'newSupplierLimit' | 'minCommission'> & {
  commissionPercent: number | null
  newSupplierLimit: number | null
  minCommission: number | null
}

const blank: Draft = {
  key: null,
  name: '',
  kind: 'goods',
  drawing: 'letter',
  commissionPercent: 5,
  newSupplierLimit: 500,
  minCommission: 0.15,
  longLead: false,
  groupsBy: 'area',
}

function CategoryDialog({ row, onClose }: { row: CategoryRow | null; onClose: () => void }) {
  const save = useSaveCategory()
  const toast = useToast()
  // Only the input of the contract, never the row's counts.
  const [form, setForm] = useState<Draft>(() => {
    if (!row) return blank
    const { key, name, kind, drawing, commissionPercent, newSupplierLimit, minCommission, longLead, groupsBy } = row
    return { key, name, kind, drawing, commissionPercent, newSupplierLimit, minCommission, longLead, groupsBy }
  })
  const set = (part: Partial<Draft>) => setForm({ ...form, ...part })
  // A-4: the kind is fixed once a product uses the category.
  const kindFixed = row !== null && row.products > 0
  const ready = form.name.trim() !== '' && form.commissionPercent !== null && form.newSupplierLimit !== null && form.minCommission !== null

  function submit(e: FormEvent) {
    e.preventDefault()
    if (!ready || form.commissionPercent === null || form.newSupplierLimit === null || form.minCommission === null) return
    const body = { ...form, commissionPercent: form.commissionPercent, newSupplierLimit: form.newSupplierLimit, minCommission: form.minCommission, name: form.name.trim(), groupsBy: form.kind === 'goods' ? 'area' : form.groupsBy, isNew: row === null }
    save.mutate(body, {
      onSuccess: () => {
        toast({ text: `${body.name}: ${rate(body.commissionPercent)}, for auctions that open from now on` })
        onClose()
      },
    })
  }

  return (
    <Dialog title={row ? row.name : 'New category'} onClose={onClose}>
      <form onSubmit={submit} className="space-y-4">
        <TextField label="Name" required maxLength={60} value={form.name} onChange={(x) => set({ name: x })} error={fieldError(save.error, 'name')} />
        <Segmented<CategoryKind>
          label="Kind"
          showLabel
          value={form.kind}
          onChange={(x) => !kindFixed && set({ kind: x })}
          options={[
            { value: 'goods', label: 'Goods' },
            { value: 'service', label: 'Service' },
          ]}
          error={fieldError(save.error, 'kind')}
        />
        {kindFixed && <p className="-mt-2 text-sm text-muted">Fixed, because {row.products} products use it.</p>}
        {form.kind === 'service' && (
          <SelectField<GroupsBy>
            label="Groups form"
            value={form.groupsBy}
            onChange={(x) => set({ groupsBy: x })}
            options={[
              { value: 'building', label: 'By building' },
              { value: 'street', label: 'By street' },
            ]}
            error={fieldError(save.error, 'groupsBy')}
          />
        )}
        <SelectField<Drawing> label="Picture" value={form.drawing} onChange={(x) => set({ drawing: x })} options={DRAWINGS} error={fieldError(save.error, 'drawing')} />
        <div className="grid grid-cols-2 gap-3">
          <NumberField
            label="Commission"
            unit="%"
            decimals={2}
            min={0}
            max={20}
            required
            value={form.commissionPercent}
            onChange={(x) => set({ commissionPercent: x })}
            hint="0 to 20 %"
            error={fieldError(save.error, 'commissionPercent')}
          />
          <MoneyField
            label="At least per household order"
            required
            value={form.minCommission}
            onChange={(x) => set({ minCommission: x })}
            error={fieldError(save.error, 'minCommission')}
          />
          <MoneyField
            label="New-supplier limit"
            required
            value={form.newSupplierLimit}
            onChange={(x) => set({ newSupplierLimit: x })}
            error={fieldError(save.error, 'newSupplierLimit')}
          />
        </div>
        <Checkbox checked={form.longLead} onChange={(x) => set({ longLead: x })} hint="Its groups close more days before delivery, as Settings say.">
          Long lead
        </Checkbox>
        <Actions error={save.error}>
          <Button type="submit" kind="primary" busy={save.isPending} disabled={!ready}>
            {row ? 'Save the category' : 'Add the category'}
          </Button>
          <Button onClick={onClose}>Back</Button>
        </Actions>
      </form>
    </Dialog>
  )
}
