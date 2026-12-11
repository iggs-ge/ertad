import { Link } from 'react-router'
import { useAdminSuppliers } from '../../api/admin'
import type { AdminSupplierRow } from '../../api/types'
import { Segmented } from '../../components/forms'
import { cellClass, EmptyState, linkClass, Loaded, numberCellClass, Page, Table, Tag } from '../../components/ui'
import { StateTag, useFilter } from '../../components/work'
import { dayWithYear } from '../../lib/format'
import { planName, supplierState } from '../../lib/labels'

/** /admin/suppliers: PRODUCT.md A-3. Suppliers sign up themselves; the admin only suspends or lifts. */
export default function SuppliersPage() {
  const query = useAdminSuppliers()
  const filter = useFilter()
  const shown = filter.get('state') || 'all'
  const fits = (x: AdminSupplierRow) => shown === 'all' || x.state === shown || (shown === 'warned' && x.record.warning !== null)
  return (
    <Page title="Suppliers" lead="They sign up themselves. A threshold suspends them by itself; here you can also suspend with a reason or lift early.">
      <Segmented
        label="Show"
        value={shown}
        onChange={(x) => filter.set('state', x === 'all' ? '' : x)}
        options={[
          { value: 'all', label: 'All' },
          { value: 'active', label: 'Active' },
          { value: 'warned', label: 'Warned' },
          { value: 'suspended', label: 'Suspended' },
        ]}
      />
      <Loaded query={query}>
        {(all) => {
          const rows = all.filter(fits)
          if (rows.length === 0) return <EmptyState title={all.length === 0 ? 'No suppliers yet' : 'No supplier fits'}>{all.length === 0 ? 'Suppliers sign up at /sell.' : 'Choose “All”.'}</EmptyState>
          return (
            <Table
              label="Suppliers"
              head={[{ text: 'Supplier' }, { text: 'State' }, { text: 'Plan' }, { text: 'Missed', right: true }, { text: 'Late', right: true }, { text: 'Rating', right: true }, { text: 'Joined' }]}
            >
              {rows.map((x) => (
                <tr key={x.id}>
                  <th scope="row" className={`min-w-48 font-normal ${cellClass}`}>
                    <Link to={`/admin/suppliers/${x.id}`} className={`inline-flex min-h-11 items-center text-[15px] font-medium ${linkClass}`}>
                      {x.name}
                    </Link>
                    <span className="block text-muted tabular-nums">{x.companyCode}</span>
                  </th>
                  <td className={`min-w-36 ${cellClass}`}>
                    <StateTag state={supplierState[x.state]} />
                    {x.record.warning && x.state === 'active' && (
                      <span className="mt-1 block">
                        <Tag tone="warn">Warned</Tag>
                      </span>
                    )}
                  </td>
                  <td className={cellClass}>{planName[x.plan]}</td>
                  <td className={numberCellClass}>{x.record.missed}</td>
                  <td className={numberCellClass}>
                    {x.record.late} of {x.record.lateOf}
                  </td>
                  <td className={numberCellClass}>{x.record.rating === null ? '–' : `${x.record.rating.toFixed(1)} (${x.record.ratings})`}</td>
                  <td className={`whitespace-nowrap ${cellClass}`}>{dayWithYear(x.joined)}</td>
                </tr>
              ))}
            </Table>
          )
        }}
      </Loaded>
    </Page>
  )
}
