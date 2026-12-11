import { useState, type FormEvent } from 'react'
import { useSaveProduct, useSeasons } from '../../api/admin'
import type { Category, Drawing, ProductInput, ProductRow, Unit } from '../../api/types'
import { unitName } from '../../lib/format'
import { useCategoryInfo } from '../supplier/categories'
import { DRAWINGS } from './drawings'
import { Checkbox, fieldError, NumberField, SelectField, TextField } from '../forms'
import { Actions, Button, Dialog } from '../ui'

const UNITS: { value: Unit; label: string }[] = [
  { value: 'kg', label: 'kg' },
  { value: 'l', label: 'l' },
  { value: 'pack', label: 'pack' },
  { value: 'piece', label: 'piece' },
  { value: 'visit', label: 'visit (service)' },
  { value: 'm3', label: 'm³' },
]

/** New product, or change one (O-11.1). `name` fills in what a household wrote. */
export function ProductDialog({ product, name = '', onSaved, onClose }: { product: ProductRow | null; name?: string; onSaved: (product: ProductRow) => void; onClose: () => void }) {
  const save = useSaveProduct()
  const categories = useCategoryInfo()
  const seasons = useSeasons().data ?? []
  const [form, setForm] = useState<Omit<ProductInput, 'smallest' | 'most'>>(
    product
      ? {
          name: product.name,
          searchWords: product.searchWords,
          category: product.category,
          unit: product.unit,
          accept: product.accept,
          active: product.active,
          drawing: product.drawing,
          seasonId: product.seasonId,
        }
      : {
          name,
          searchWords: '',
          category: 'foodBasics',
          unit: 'kg',
          accept: '',
          active: true,
          drawing: null,
          seasonId: null,
        },
  )
  const [smallest, setSmallest] = useState<number | null>(product?.smallest ?? 1)
  const [most, setMost] = useState<number | null>(product?.most ?? null)
  const set = (part: Partial<typeof form>) => setForm({ ...form, ...part })

  function submit(e: FormEvent) {
    e.preventDefault()
    if (smallest === null || most === null) return
    save.mutate(
      {
        id: product?.id ?? null,
        ...form,
        name: form.name.trim(),
        smallest,
        most,
      },
      { onSuccess: onSaved },
    )
  }

  return (
    <Dialog title={product ? product.name : 'New product'} onClose={onClose}>
      <form onSubmit={submit} className="space-y-4">
        <TextField label="Name" required maxLength={80} value={form.name} onChange={(x) => set({ name: x })} error={fieldError(save.error, 'name')} />
        <TextField
          label="Georgian words for the search"
          value={form.searchWords}
          onChange={(x) => set({ searchWords: x })}
          placeholder="კარტოფილი"
          hint="Members find the product with them too."
          error={fieldError(save.error, 'searchWords')}
        />
        <div className="grid grid-cols-2 gap-3">
          <SelectField<Category>
            label="Category"
            value={form.category}
            onChange={(x) => set({ category: x })}
            options={categories.list.map((x) => ({
              value: x.key,
              label: x.name,
            }))}
          />
          <SelectField
            label="Unit"
            value={form.unit}
            onChange={(x) => set({ unit: x })}
            options={UNITS}
            disabled={product?.unitFixed}
            hint={product?.unitFixed ? 'Fixed, because households already want it.' : undefined}
            error={fieldError(save.error, 'unit')}
          />
          <NumberField
            label="Smallest amount"
            hint="Amounts go up in this step."
            unit={unitName(1, form.unit)}
            decimals={3}
            min={0.001}
            max={100_000}
            required
            value={smallest}
            onChange={setSmallest}
            error={fieldError(save.error, 'smallest')}
          />
          <NumberField label="Most per household" unit={unitName(1, form.unit)} decimals={3} min={smallest ?? 0.001} max={100_000} required value={most} onChange={setMost} error={fieldError(save.error, 'most')} />
        </div>
        <TextField
          label="What we accept"
          value={form.accept}
          maxLength={300}
          onChange={(x) => set({ accept: x })}
          placeholder="Class 1, washed or not, 4 to 8 cm"
          hint="Brands, grade, size. Members and suppliers read this."
          error={fieldError(save.error, 'accept')}
        />
        <div className="grid grid-cols-2 gap-3">
          <SelectField<Drawing | ''>
            label="Picture"
            value={form.drawing ?? ''}
            onChange={(x) => set({ drawing: x === '' ? null : x })}
            options={[{ value: '', label: "The category's" }, ...DRAWINGS]}
            hint="One of the drawings that come with Ertad."
            error={fieldError(save.error, 'drawing')}
          />
          <SelectField<string>
            label="Season"
            value={form.seasonId === null ? '' : String(form.seasonId)}
            onChange={(x) => set({ seasonId: x === '' ? null : Number(x) })}
            options={[{ value: '', label: 'All year' }, ...seasons.map((s) => ({ value: String(s.id), label: s.name }))]}
            hint="Outside its season the product cannot be wished for."
            error={fieldError(save.error, 'seasonId')}
          />
        </div>
        <Checkbox checked={form.active} onChange={(x) => set({ active: x })} hint="Not active means no new wishes. Its groups go on.">
          Active
        </Checkbox>
        <Actions error={save.error}>
          <Button type="submit" kind="primary" busy={save.isPending}>
            {product ? 'Save the product' : 'Add the product'}
          </Button>
          <Button onClick={onClose}>Back</Button>
        </Actions>
      </form>
    </Dialog>
  )
}
