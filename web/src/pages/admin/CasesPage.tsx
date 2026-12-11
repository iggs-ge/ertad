import { useState, type FormEvent } from 'react'
import { answersItself, useCannotGet, useCases, useDecideProblem, useMatchWish, useMismatchDone, usePasswordRequestDone } from '../../api/admin'
import type { Case, Product, Unit } from '../../api/types'
import { PasswordLinkDialog } from '../../components/admin/PasswordLink'
import { ProductPicker } from '../../components/Combobox'
import { AmountField, ChoiceCards, TextArea, NumberField } from '../../components/forms'
import { useToast } from '../../components/toast'
import { ActionError, Actions, Button, ButtonLink, Card, Dialog, EmptyState, Facts, Loaded, Page, Section, Tag } from '../../components/ui'
import { amount, money, time } from '../../lib/format'
import { caseKind } from '../../lib/labels'

/** /admin/cases: PRODUCT.md A-2, the only to-do list. What needs the admin first, then what answers itself on its date; oldest first in each. */
export default function CasesPage() {
  const query = useCases()
  return (
    <Page title="Cases" lead="What the rules cannot decide. Everything else runs by itself.">
      <Loaded query={query}>
        {(cases) =>
          cases.length > 0 ? (
            <div className="space-y-8">
              <CaseList title="Needs you" cases={cases.filter((c) => !answersItself(c))} />
              <CaseList title="Answers itself if you do nothing" hint="On its date the rule decides. Act only when you know better." cases={cases.filter(answersItself)} />
            </div>
          ) : (
            <EmptyState title="Nothing needs you">
              Disputed problems, password requests, free text wishes, failed payments, provider mismatches, receipt prices far from yours and services without a reference price come here when they happen.
            </EmptyState>
          )
        }
      </Loaded>
    </Page>
  )
}

function CaseList({ title, hint, cases }: { title: string; hint?: string; cases: Case[] }) {
  if (cases.length === 0) return null
  return (
    <Section title={`${title} (${cases.length})`} hint={hint}>
      <ul className="space-y-3">
        {cases.map((x) => (
          <li key={`${x.kind}-${x.id}`}>
            <CaseCard item={x} />
          </li>
        ))}
      </ul>
    </Section>
  )
}

function CaseCard({ item }: { item: Case }) {
  // A case that answers itself never asks for the admin's first look: its buttons are secondary.
  const lead = answersItself(item) ? 'secondary' : 'primary'
  const [open, setOpen] = useState<'decide' | 'match' | 'cannot' | 'link' | null>(null)
  const done = usePasswordRequestDone()
  const mismatchDone = useMismatchDone()
  const toast = useToast()
  return (
    <Card>
      <div className="flex flex-wrap items-start justify-between gap-x-4 gap-y-2">
        <div className="min-w-0">
          <p className="text-lg leading-snug font-semibold wrap-anywhere">{item.title}</p>
          <p className="text-sm text-muted">Since {time(item.at)}</p>
        </div>
        <div className="flex flex-wrap gap-2">
          <Tag tone={item.kind === 'disputedProblem' || item.kind === 'failedPayment' || item.kind === 'mismatch' || item.kind === 'systemError' ? 'warn' : 'neutral'} icon="info">
            {caseKind[item.kind]}
          </Tag>
          {item.refundsBy && <Tag>By itself on {time(item.refundsBy)}</Tag>}
        </div>
      </div>
      <p className="mt-2 max-w-[70ch] text-[15px] wrap-anywhere">{item.text}</p>
      {/* R-6: without the admin, the claim record decides by itself at refundsBy. The sentence is the server's. */}
      {item.problem && <p className="mt-1 text-[15px] font-medium">{item.problem.byRule}</p>}
      {/* Version 5 (M-17, P-16): what the admin does about a price case. The numbers are in the server's text above. */}
      {item.kind === 'receiptsOff' && (
        <p className="mt-1 text-[15px] text-muted">Receipts do not move the shop price while they are this far from your entry. Check the shop and enter a new price if yours is old.</p>
      )}
      {item.kind === 'noReferencePrice' && (
        <p className="mt-1 text-[15px] text-muted">A service needs a reference price before its groups can get a ceiling. Enter one on the product.</p>
      )}

      {item.problem && (
        <div className="mt-3">
          <Facts
            items={[
              // M-13.6 (version 5.2): a captain drop is one case for all its flats; its products have different units, so no quantity is shown.
              ...(item.problem.captainDrop
                ? [
                    { label: 'Products', value: item.problem.product },
                    { label: 'Reported by', value: item.problem.household },
                    { label: 'Supplier', value: item.problem.supplierName },
                    { label: 'For the captain', value: `${money(item.problem.refundIfAll)} of the supplier's payout goes to Ertad` },
                  ]
                : [
                    {
                      label: 'Order',
                      value: `${item.problem.product}, order ${item.problem.orderId}`,
                    },
                    { label: 'Household', value: item.problem.household },
                    { label: 'Supplier', value: item.problem.supplierName },
                    {
                      label: 'Claimed',
                      value: `${claimed(item.problem.quantity, item.problem.unit)}; refund ${money(item.problem.refundIfAll)} if all of it is refunded`,
                    },
                  ]),
              {
                label: item.problem.captainDrop ? 'Captain says' : 'Household says',
                value: `“${item.problem.householdText}”`,
              },
              {
                label: 'Supplier says',
                value: `“${item.problem.supplierReason}”`,
              },
              ...(item.problem.part !== null
                ? [
                    {
                      label: 'Part offered',
                      value: `${claimed(item.problem.part, item.problem.unit)}, declined. A decision is never below it.`,
                    },
                  ]
                : []),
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
          <Button kind={lead} onClick={() => setOpen('decide')}>
            Decide
          </Button>
        )}
        {item.kind === 'freeText' && (
          <>
            <Button kind={lead} onClick={() => setOpen('match')}>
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
        {item.kind === 'mismatch' && (
          <Button
            kind="primary"
            busy={mismatchDone.isPending}
            onClick={() =>
              mismatchDone.mutate(item.id, {
                onSuccess: () => toast({ text: 'Mismatch marked as looked at' }),
              })
            }
          >
            I looked at it
          </Button>
        )}
        {item.link && (
          <ButtonLink to={item.link} kind={item.kind === 'disputedProblem' || item.kind === 'freeText' || item.kind === 'passwordRequest' ? 'plain' : 'secondary'}>
            Open
          </ButtonLink>
        )}
      </div>
      <ActionError error={done.error ?? mismatchDone.error} />
      {open === 'decide' && item.problem && <DecideDialog item={item} onClose={() => setOpen(null)} />}
      {open === 'match' && item.wish && <MatchDialog item={item} onClose={() => setOpen(null)} />}
      {open === 'cannot' && item.wish && <CannotGetDialog item={item} onClose={() => setOpen(null)} />}
      {open === 'link' && <PasswordLinkDialog email={item.email ?? ''} onClose={() => setOpen(null)} />}
    </Card>
  )
}

const number3 = (value: number) => value.toLocaleString('en-US', { maximumFractionDigits: 3 })
/** A claimed quantity with its unit ("1 kg"); a captain drop has none. */
const claimed = (value: number, unit: Unit | null) => (unit ? amount(value, unit) : number3(value))

/** R-6: refund a quantity up to what was claimed, or refuse. Both sides read the reason. */
function DecideDialog({ item, onClose }: { item: Case; onClose: () => void }) {
  const problem = item.problem!
  const drop = problem.captainDrop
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
          toast({ text: drop ? 'Decided. Captain and supplier are told.' : 'Decided. Household and supplier are told.' })
          onClose()
          // The decided case leaves the list with its Decide button: focus goes to the page, not to its top.
          document.getElementById('main')?.focus()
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
          options={
            drop
              ? [
                  {
                    value: 'refund',
                    label: 'For the captain',
                    text: `Every flat in full: ${money(problem.refundIfAll)} of the supplier's payout goes to Ertad, which refunded the neighbours already. It counts as missed for the supplier.`,
                  },
                  {
                    value: 'refuse',
                    label: 'For the supplier',
                    text: 'The supplier is paid. The drop stays on the captain’s record.',
                  },
                ]
              : [
                  {
                    value: 'refund',
                    label: 'Refund',
                    text: `At most the ${claimed(problem.quantity, problem.unit)} claimed. It comes out of the supplier's payout.`,
                  },
                  {
                    value: 'refuse',
                    label: 'Refuse',
                    text: 'Nothing is refunded. The supplier is paid.',
                  },
                ]
          }
        />
        {/* A captain drop is decided whole: any quantity decides every flat for the captain (TECHNICAL 16), so no field. */}
        {choice === 'refund' && !drop && (
          <NumberField
            label="Quantity to refund"
            decimals={3}
            min={problem.part ?? 0.001}
            max={problem.quantity}
            required
            value={quantity}
            onChange={setQuantity}
            hint={`Claimed: ${claimed(problem.quantity, problem.unit)}.${problem.part !== null ? ` The supplier offered ${claimed(problem.part, problem.unit)}; not less.` : ''}`}
          />
        )}
        <p className="text-sm text-muted">{problem.byRule}</p>
        <TextArea label="Reason" hint={drop ? 'The captain and the supplier read it.' : 'The household and the supplier read it.'} rows={3} maxLength={1000} required value={reason} onChange={setReason} />
        <Actions error={decide.error}>
          <Button type="submit" kind="primary" busy={decide.isPending} disabled={choice === null}>
            {drop ? (choice === 'refuse' ? 'Decide for the supplier' : 'Decide for the captain') : choice === 'refuse' ? 'Refuse the refund' : 'Refund'}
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
