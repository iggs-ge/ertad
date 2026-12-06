import { useState } from 'react'
import { useCategories, useSaveCategory } from '../../api/admin'
import type { CategoryRow } from '../../api/types'
import { categoryName } from '../../lib/labels'
import { NumberField } from '../forms'
import { useToast } from '../toast'
import { ActionError, Button, Loaded } from '../ui'
import { rate } from '../work'

/** A-4, A-7: the commission of each category, 0 to 20 %. A change counts for auctions that open later. */
export function CategoryRates({ commissionOn }: { commissionOn: boolean | null }) {
  const query = useCategories()
  return (
    <Loaded query={query} rows={2}>
      {(rows) => (
        <>
          {commissionOn === false && <p className="mb-3 text-warn">Commission is switched off below: no category takes one now.</p>}
          <ul className="divide-y divide-line rounded-xl border border-line bg-surface">
            {rows.map((x) => (
              <Rate key={x.category} row={x} />
            ))}
          </ul>
        </>
      )}
    </Loaded>
  )
}

function Rate({ row }: { row: CategoryRow }) {
  const save = useSaveCategory()
  const toast = useToast()
  const [value, setValue] = useState<number | null>(row.commissionPercent)
  const changed = value !== null && value !== row.commissionPercent
  return (
    <li className="px-4 py-3 sm:px-5">
      <div className="flex flex-wrap items-end gap-x-4 gap-y-2">
        <div className="min-w-44 flex-1">
          <p className="font-medium">{categoryName[row.category]}</p>
          <p className="text-sm text-muted">
            {row.products} products, now {rate(row.commissionPercent)}
          </p>
        </div>
        <div className="w-32">
          <NumberField label={`Commission of ${categoryName[row.category]}`} hideLabel unit="%" decimals={2} min={0} max={20} required value={value} onChange={setValue} />
        </div>
        <Button
          disabled={!changed}
          busy={save.isPending}
          onClick={() =>
            value !== null &&
            save.mutate(
              { category: row.category, commissionPercent: value },
              {
                onSuccess: () =>
                  toast({
                    text: `${categoryName[row.category]}: ${rate(value)} for auctions that open from now on`,
                  }),
              },
            )
          }
        >
          Save
        </Button>
      </div>
      <ActionError error={save.error} />
    </li>
  )
}
