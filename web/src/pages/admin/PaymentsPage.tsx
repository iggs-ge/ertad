import { usePayments, useRetryPayment } from '../../api/admin'
import type { PaymentState } from '../../api/types'
import { Segmented } from '../../components/forms'
import { useToast } from '../../components/toast'
import { ActionError, Button, cellClass, EmptyState, Loaded, numberCellClass, Page, Table, Tag } from '../../components/ui'
import { useFilter } from '../../components/work'
import { money, time } from '../../lib/format'
import { paymentKind } from '../../lib/labels'

/** /admin/payments: PRODUCT.md A-6. Every operation of the provider, newest first. Only the test provider exists. */
export default function PaymentsPage() {
  const filter = useFilter()
  const state = (filter.get('state') || undefined) as PaymentState | undefined
  const query = usePayments({ state })
  const retry = useRetryPayment()
  const toast = useToast()
  return (
    <Page title="Payments" lead="Test provider: no real money, no card numbers.">
      <Segmented
        label="Show"
        value={state ?? 'all'}
        onChange={(x) => filter.set('state', x === 'all' ? '' : x)}
        options={[
          { value: 'all', label: 'All' },
          { value: 'failed', label: 'Failed' },
          { value: 'succeeded', label: 'Succeeded' },
        ]}
      />
      <ActionError error={retry.error} />
      <Loaded query={query}>
        {(rows) =>
          rows.length > 0 ? (
            <Table label="Payments" head={[{ text: 'Operation' }, { text: 'For' }, { text: 'Amount', right: true }, { text: 'State' }, { text: 'Reference' }, { text: 'Time' }]}>
              {rows.map((x) => (
                <tr key={x.id}>
                  <th scope="row" className={`min-w-32 font-normal ${cellClass}`}>
                    <span className="font-medium">{paymentKind[x.kind]}</span>
                    <span className="block text-muted">{x.provider}</span>
                  </th>
                  <td className={`min-w-44 ${cellClass}`}>
                    {x.household && <span className="block">{x.household}</span>}
                    {x.supplierName && <span className="block">{x.supplierName}</span>}
                    {x.orderId !== null && <span className="block text-muted">Order {x.orderId}</span>}
                  </td>
                  <td className={numberCellClass}>{money(x.amount)}</td>
                  <td className={`min-w-40 ${cellClass}`}>
                    {x.state === 'failed' ? <Tag tone="bad">Failed</Tag> : <Tag tone="good">Succeeded</Tag>}
                    {x.error && <span className="mt-1 block text-bad">{x.error}</span>}
                    {x.canRetry && (
                      <Button
                        kind="plain"
                        className="-ml-2"
                        busy={retry.isPending && retry.variables === x.id}
                        onClick={() =>
                          retry.mutate(x.id, {
                            onSuccess: (p) =>
                              toast({
                                text: p.state === 'succeeded' ? 'Done on the second try' : 'Failed again',
                              }),
                          })
                        }
                      >
                        Try again
                      </Button>
                    )}
                  </td>
                  <td className={`font-mono text-xs break-all ${cellClass}`}>{x.reference ?? '–'}</td>
                  <td className={`whitespace-nowrap ${cellClass}`}>{time(x.at)}</td>
                </tr>
              ))}
            </Table>
          ) : (
            <EmptyState title={state === 'failed' ? 'No failed payment' : 'No payments yet'}>Holds, takes, refunds and payouts appear here as they happen.</EmptyState>
          )
        }
      </Loaded>
    </Page>
  )
}
