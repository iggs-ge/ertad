import { useMutation, useQueryClient, type QueryKey } from '@tanstack/react-query'
import { useRef } from 'react'
import { ApiError } from './client'
import { keys, type Side } from './keys'

/**
 * A change that a person asks for.
 * - The same action sent again (double tap, connection lost) keeps its Idempotency-Key, so the server does it once. A second tap while the first
 *   is still on its way sends nothing and waits for the same answer: account endpoints keep no request log (TECHNICAL 3.2), so a second
 *   sign-up would be refused as "email in use" (5.1 findings round 3).
 * - The answer is the new state of the thing. `answers` says which GET it stands for, so the page shows it at once.
 * - Then the side and the session are asked again. Also after a 409, because the page showed something old.
 */
export function useAction<Input, Output>(
  send: (input: Input, key: string) => Promise<Output>,
  { side, answers, saves = () => true }: { side: Side; answers?: (output: Output, input: Input) => QueryKey; saves?: (input: Input) => boolean },
) {
  const client = useQueryClient()
  const action = useRef<{ input: string; key: string; sent?: Promise<Output> } | null>(null)

  // A moment later, so that a dialog that closes after the action does not ask for its data once more.
  const askAgain = () => setTimeout(() => {
    for (const changed of new Set<Side>([side, 'public'])) void client.invalidateQueries({ queryKey: keys.side(changed) })
    void client.invalidateQueries({ queryKey: keys.session })
  })

  return useMutation({
    mutationFn: (input: Input) => {
      const text = JSON.stringify(input) ?? ''
      if (action.current?.input !== text) action.current = { input: text, key: crypto.randomUUID() }
      const current = action.current
      current.sent ??= send(input, current.key).finally(() => (current.sent = undefined))
      return current.sent
    },
    onSuccess: (output, input) => {
      action.current = null
      if (!saves(input)) return
      if (answers) client.setQueryData(answers(output, input), output)
      askAgain()
    },
    onError: (error) => {
      if (error instanceof ApiError && error.status === 409) askAgain()
    },
  })
}
