import { useFreshRecoveryCode } from '../../api/account'
import { RecoveryCodeNotice } from '../RecoveryCode'

/**
 * M-1, version 5: a new member's recovery code is shown after the household's first join or saved list (`Household.recoveryDue`), not at sign-up.
 * It is kept in memory only; after a reload Household reminds the member to make a new one.
 */
export function RecoveryDueNotice() {
  const [code, clear] = useFreshRecoveryCode()
  if (!code) return null
  return (
    <div className="mb-6">
      <RecoveryCodeNotice code={code} onSaved={clear} />
    </div>
  )
}
