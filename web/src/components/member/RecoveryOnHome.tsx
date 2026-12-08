import { useLocation, useNavigate } from 'react-router'
import { RecoveryCodeNotice } from '../RecoveryCode'

// M-1: after joining a household with a new account, and after a new password by the recovery code, Home shows the new code once.
// It travels in the state of the history entry, never in the address, and is gone after "I saved it".

export function useHomeWithCode() {
  const navigate = useNavigate()
  return (recoveryCode: string) => void navigate('/', { replace: true, state: { recoveryCode } })
}

export function RecoveryCodeFromState() {
  const location = useLocation()
  const navigate = useNavigate()
  const code = (location.state as { recoveryCode?: unknown } | null)?.recoveryCode
  if (typeof code !== 'string') return null
  return <RecoveryCodeNotice code={code} onSaved={() => void navigate(location.pathname, { replace: true, state: null })} />
}
