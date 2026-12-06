import { useState, type FormEvent } from 'react'
import { useCannotGet, useCases, useDecideProblem, useMatchWish, usePasswordRequestDone } from '../../api/admin'
import type { Case, Product } from '../../api/types'
import { PasswordLinkDialog } from '../../components/admin/PasswordLink'
import { ProductPicker } from '../../components/Combobox'
import { AmountField, ChoiceCards, TextArea, NumberField } from '../../components/forms'
import { useToast } from '../../components/toast'
import { ActionError, Actions, Button, ButtonLink, Card, Dialog, EmptyState, Facts, Loaded, Page, Tag } from '../../components/ui'
import { amount, money, time } from '../../lib/format'
import { caseKind } from '../../lib/labels'

/** /admin/cases: PRODUCT.md A-2, the only to-do list. Oldest first. */
export default function CasesPage() {
  const query = useCases()
  return (
    <Page title="Cases" lead="What the rules cannot decide. Everything else runs by itself.">
      <Loaded query={query}>
        {(cases) =>
          cases.length > 0 ? (
            <ul className="space-y-3">
              {cases.map((x) => (
                <li key={`${x.kind}-${x.id}`}>
                  <CaseCard item={x} />
                </li>
              ))}
            </ul>
          ) : (
            <EmptyState title="Nothing needs you">Disputed problems, password requests, free text wishes and failed payments come here when they happen.</EmptyState>
          )
        }
      </Loaded>
    </Page>
  )
}

function CaseCard({ item }: { item: Case }) {
  const [open, setOpen] = useState<'decide' | 'match' | 'cannot' | 'link' | null>(null)
  const done = usePasswordRequestDone()
  const toast = useToast()
  return (
    <Card>
      <div className="flex flex-wrap items-start justify-between gap-x-4 gap-y-2">
        <div className="min-w-0">
          <p className="text-lg leading-snug font-semibold break-words">{item.title}</p>
          <p className="text-sm text-muted">Since {time(item.at)}</p>
        </div>
        <Tag tone={item.kind === 'disputedProblem' || item.kind === 'failedPayment' || item.kind === 'systemError' ? 'warn' : 'neutral'} icon="info">
          {caseKind[item.kind]}
        </Tag>
      </div>
      <p className="mt-2 max-w-[70ch] text-[15px] break-words">{item.text}</p>
      {item.refundsBy && <p className="mt-1 text-[15px] font-medium">Without a decision the household gets the refund by itself on {time(item.refundsBy)}.</p>}

      {item.problem && (
        <div className="mt-3">
          <Facts
            items={[
              {
                label: 'Order',
                value: `${item.problem.product}, order ${item.problem.orderId}`,
              },
              { label: 'Household', value: item.problem.household },
              { label: 'Supplier', value: item.problem.supplierName },
              {
                label: 'Claimed',
                value: `Quantity ${number3(item.problem.quantity)}; refund ${money(item.problem.refundIfAll)} if all of it is refunded`,
              },
              {
                label: 'Household says',
                value: `“${item.problem.householdText}”`,
              },
              {
                label: 'Supplier says',
                value: `“${item.problem.supplierReason}”`,
              },
            ]}
          />
        </div>
      )}
      {item.wish && (
        <div className="mt-3">
          <Facts
            items={[
              {
                label: 'Written',
                value: `“${item.wish.freeText}”${item.wish.freeAmount ? `, ${item.wish.freeAmount}` : ''}`,
              },
              {
                label: 'Household',
                value: `${item.wish.household}, ${item.wish.areaName}`,
              },
            ]}
          />
        </div>
      )}

      <div className="mt-4 flex flex-wrap gap-2">
        {item.kind === 'disputedProblem' && (
          <Button kind="primary" onClick={() => setOpen('decide')}>
            Decide
          </Button>
        )}
        {item.kind === 'freeText' && (
          <>
            <Button kind="primary" onClick={() => setOpen('match')}>
              Match a product
            </Button>
            <Button onClick={() => setOpen('cannot')}>We cannot get this</Button>
          </>
        )}
        {item.kind === 'passwordRequest' && (
          <>
            <Button kind="primary" onClick={() => setOpen('link')}>
              Make a password link
            </Button>
            <Button
              busy={done.isPending}
              onClick={() =>
                done.mutate(item.id, {
                  onSuccess: () => toast({ text: 'Request marked done' }),
                })
              }
            >
              Mark as done
            </Button>
          </>
        )}
        {item.link && (
          <ButtonLink to={item.link} kind={item.kind === 'disputedProblem' || item.kind === 'freeText' || item.kind === 'passwordRequest' ? 'plain' : 'secondary'}>
            Open
          </ButtonLink>
        )}
      </div>
      <ActionError error={done.error} />
      {open === 'decide' && item.problem && <DecideDialog item={item} onClose={() => setOpen(null)} />}
      {open === 'match' && item.wish && <MatchDialog item={item} onClose={() => setOpen(null)} />}
      {open === 'cannot' && item.wish && <CannotGetDialog item={item} onClose={() => setOpen(null)} />}
      {open === 'link' && <PasswordLinkDialog email={item.email ?? ''} onClose={() => setOpen(null)} />}
    </Card>
  )
}

const number3 = (value: number) => value.toLocaleString('en-US', { maximumFractionDigits: 3 })

/** R-6: refund a quantity up to what was claimed, or refuse. Both sides read the reason. */
function DecideDialog({ item, onClose }: { item: Case; onClose: () => void }) {
  const problem = item.problem!
  const decide = useDecideProblem()
  const toast = useToast()
  const [choice, setChoice] = useState<'refund' | 'refuse' | null>(null)
  const [quantity, setQuantity] = useState<number | null>(problem.quantity)
  const [reason, setReason] = useState('')
  function submit(e: FormEvent) {
    e.preventDefault()
    if (choice === null || (choice === 'refund' && quantity === null)) return
    decide.mutate(
      {
        id: item.id,
        quantity: choice === 'refund' ? quantity : null,
        reason: reason.trim(),
      },
      {
        onSuccess: () => {
          toast({ text: 'Decided. Household and supplier are told.' })
          onClose()
        },
      },
    )
  }
  return (
    <Dialog title={item.title} onClose={onClose}>
      <form onSubmit={submit} className="space-y-4">
        <ChoiceCards
          label="Decision"
          required
          value={choice}
          onChange={setChoice}
          options={[
            {
              value: 'refund',
              label: 'Refund',
              text: `At most the ${number3(problem.quantity)} claimed. It comes out of the supplier's payout.`,
            },
            {
              value: 'refuse',
              label: 'Refuse',
              text: 'Nothing is refunded. The supplier is paid.',
            },
          ]}
        />
        {choice === 'refund' && (
          <NumberField label="Quantity to refund" decimals={3} min={0.001} max={problem.quantity} required value={quantity} onChange={setQuantity} hint={`Claimed: ${number3(problem.quantity)}.`} />
        )}
        <TextArea label="Reason" hint="The household and the supplier read it." rows={3} maxLength={1000} required value={reason} onChange={setReason} />
        <Actions error={decide.error}>
          <Button type="submit" kind="primary" busy={decide.isPending} disabled={choice === null}>
            {choice === 'refuse' ? 'Refuse the refund' : 'Refund'}
          </Button>
          <Button onClick={onClose}>Back</Button>
        </Actions>
      </form>
    </Dialog>
  )
}

function MatchDialog({ item, onClose }: { item: Case; onClose: () => void }) {
  const match = useMatchWish()
  const toast = useToast()
  const [product, setProduct] = useState<Product | null>(null)
  const [quantity, setQuantity] = useState<number | null>(null)
  function submit(e: FormEvent) {
    e.preventDefault()
    if (!product || quantity === null) return
    match.mutate(
      { id: item.id, productId: product.id, amount: quantity },
      {
        onSuccess: () => {
          toast({
            text: `Matched with ${product.name}. The household is told.`,
          })
          onClose()
        },
      },
    )
  }
  return (
    <Dialog title={`Match “${item.wish!.freeText}”`} onClose={onClose}>
      <form onSubmit={submit} className="space-y-4">
        {product ? (
          <p className="flex flex-wrap items-center gap-3">
            <span className="font-medium">{product.name}</span>
            <Button kind="plain" onClick={() => setProduct(null)}>
              Choose another
            </Button>
          </p>
        ) : (
          <ProductPicker
            label="Product of the catalogue"
            onPick={(hit) => {
              setProduct(hit.product)
              setQuantity(hit.product.smallest)
            }}
          />
        )}
        {product && (
          <AmountField
            label="Amount"
            unit={product.unit}
            smallest={product.smallest}
            most={product.most}
            value={quantity}
            onChange={setQuantity}
            hint={item.wish!.freeAmount ? `They wrote: ${item.wish!.freeAmount}` : undefined}
          />
        )}
        <Actions error={match.error}>
          <Button type="submit" kind="primary" busy={match.isPending} disabled={!product || quantity === null}>
            {product && quantity !== null ? `Match with ${amount(quantity, product.unit)} of ${product.name}` : 'Match'}
          </Button>
          <Button onClick={onClose}>Back</Button>
        </Actions>
      </form>
    </Dialog>
  )
}

function CannotGetDialog({ item, onClose }: { item: Case; onClose: () => void }) {
  const cannot = useCannotGet()
  const toast = useToast()
  const [text, setText] = useState('We cannot get this at the moment.')
  function submit(e: FormEvent) {
    e.preventDefault()
    cannot.mutate(
      { id: item.id, text: text.trim() },
      {
        onSuccess: () => {
          toast({ text: 'Answered. The wish ends.' })
          onClose()
        },
      },
    )
  }
  return (
    <Dialog title={`We cannot get “${item.wish!.freeText}”`} onClose={onClose}>
      <form onSubmit={submit} className="space-y-4">
        <TextArea label="Answer to the household" rows={3} maxLength={1000} required value={text} onChange={setText} hint="The wish ends with this answer." />
        <Actions error={cannot.error}>
          <Button type="submit" kind="primary" busy={cannot.isPending}>
            Send the answer
          </Button>
          <Button onClick={onClose}>Back</Button>
        </Actions>
      </form>
    </Dialog>
  )
}
