import { useNavigate } from 'react-router'
import { useConnectPayout } from '../../api/supplier'
import { Button, Due } from '../ui'

/** S-1.2: no bid before a payout account is connected. The test provider gives a reference; Ertad keeps nothing else. */
export function PayoutDue() {
  const connect = useConnectPayout()
  const navigate = useNavigate()
  return (
    <Due
      title="Connect a payout account before your first bid"
      action={
        <Button kind="primary" busy={connect.isPending} onClick={() => connect.mutate({}, { onSuccess: (x) => void navigate(x.checkoutPath) })}>
          Connect payout account
        </Button>
      }
    >
      This opens the test provider: a test payout account, no real money. Ertad never stores bank or card numbers.
      {connect.error ? <span className="mt-1 block text-bad">Could not open the test provider. Try again.</span> : null}
    </Due>
  )
}
