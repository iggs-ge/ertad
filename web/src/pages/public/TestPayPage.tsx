import { useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useNavigate, useParams } from 'react-router'
import { useSession } from '../../api/account'
import { useApproveCheckout, useCheckout, useDeclineCheckout } from '../../api/testProvider'
import type { TestCheckout } from '../../api/types'
import { Checkbox } from '../../components/forms'
import { Icon } from '../../components/icons'
import { ActionError, Button, ButtonLink, Loaded, Page } from '../../components/ui'
import { money } from '../../lib/format'
import { checkoutPurpose } from '../../lib/labels'

/** /test-pay/:id: the hosted page of the built-in test provider (M-6.2, S-1.2, S-6). No card number is asked or stored. */
export default function TestPayPage() {
  const { id = '' } = useParams()
  const checkout = useCheckout(id)
  return (
    <Page title="Test provider" narrow>
      <Loaded query={checkout}>{(data) => <Checkout checkout={data} reload={() => void checkout.refetch()} />}</Loaded>
    </Page>
  )
}

function Checkout({ checkout, reload }: { checkout: TestCheckout; reload: () => void }) {
  const client = useQueryClient()
  const navigate = useNavigate()
  const approve = useApproveCheckout()
  const decline = useDeclineCheckout()
  const [saveCard, setSaveCard] = useState(false)
  // TECHNICAL 6.2 (v5): a payer's foreign card needs the "3-D Secure (test)" tick before it can be approved; the server checks it too.
  const foreign = checkout.foreign ?? false
  const [secure, setSecure] = useState(false)
  // A payer paying for its household with a card already saved has nothing to save: PayerFlow.Paid keeps the saved one (8.9).
  const payer = useSession().data?.payer
  const canSave = checkout.canSaveCard && !(foreign && payer?.cardSaved)
  // Everything the person saw before may have changed: holds, a saved card, a plan.
  const back = ({ returnPath }: { returnPath: string }) => {
    void client.invalidateQueries()
    void navigate(returnPath)
  }
  // Answered meanwhile in another window (5.1 findings round 3): the server says not found; ask again, so the page shows approved, declined or expired
  // with "Back to Ertad" instead of the buttons under an error. A real error stays, as the checkout is still open.
  const answered = { onSuccess: back, onError: reload }
  const busy = approve.isPending || decline.isPending
  return (
    <div className="overflow-hidden rounded-xl border-2 border-dashed border-warn bg-surface">
      <p className="flex items-center gap-2 bg-warn-soft px-4 py-3 font-semibold text-warn sm:px-6">
        <Icon name="warning" />
        Test payment: no real money
      </p>
      <div className="space-y-5 p-4 sm:p-6">
        <div>
          <p className="text-sm text-muted">Ertad asks for: {checkoutPurpose[checkout.purpose].toLowerCase()}</p>
          <h2 className="text-xl font-semibold">{checkout.title}</h2>
        </div>
        {checkout.lines.length > 0 && (
          <dl className="tabular-nums">
            {checkout.lines.map((x, i) => (
              <div key={i} className="flex justify-between gap-4 py-1">
                <dt className="min-w-0">{x.text}</dt>
                <dd className="shrink-0">{money(x.amount)}</dd>
              </div>
            ))}
          </dl>
        )}
        {checkout.total !== null && (
          <p className="flex items-baseline justify-between gap-4 border-t border-line pt-2.5 font-semibold tabular-nums">
            <span>Total</span>
            <span className="text-2xl">{money(checkout.total)}</span>
          </p>
        )}
        {checkout.state === 'open' ? (
          <>
            <p className="text-[15px] text-muted">This is the built-in test provider. It asks for no card number and stores none. Choose what the provider answers.</p>
            {foreign && (
              <div className="space-y-2 rounded-lg border border-line p-3">
                <p className="font-medium">Foreign test card</p>
                <Checkbox checked={secure} onChange={setSecure} hint="Your bank abroad would ask you to confirm. Here you tick it.">
                  3-D Secure (test)
                </Checkbox>
              </div>
            )}
            {canSave && (
              <Checkbox
                checked={saveCard}
                onChange={setSaveCard}
                hint={foreign ? 'Then what your family buys automatically is held on this card, within your limit.' : 'Then we can hold the price for you when you buy automatically.'}
              >
                Save this test card for automatic yes
              </Checkbox>
            )}
            <div className="grid grid-cols-2 gap-2">
              <Button kind="primary" className="min-h-12" busy={approve.isPending} disabled={busy || (foreign && !secure)} onClick={() => approve.mutate({ id: checkout.id, saveCard: canSave && saveCard, threeDs: secure }, answered)}>
                Approve (test)
              </Button>
              <Button className="min-h-12" busy={decline.isPending} disabled={busy} onClick={() => decline.mutate(checkout.id, answered)}>
                Decline (test)
              </Button>
            </div>
            <ActionError error={approve.error ?? decline.error} />
          </>
        ) : (
          <div className="space-y-3">
            <p>{checkout.state === 'approved' ? 'This was approved.' : checkout.state === 'declined' ? 'This was declined.' : 'This has expired. Start again in Ertad.'}</p>
            <ButtonLink kind="primary" to={checkout.returnPath}>
              Back to Ertad
            </ButtonLink>
          </div>
        )}
      </div>
    </div>
  )
}
