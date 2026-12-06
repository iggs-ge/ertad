import { useState } from 'react'
import { useAnswerProblem, useSupplierProblems } from '../../api/supplier'
import type { SupplierProblem } from '../../api/types'
import { useToast } from '../../components/toast'
import { ActionError, Button, Card, ConfirmDialog, EmptyState, Facts, Loaded, Page, Section } from '../../components/ui'
import { ReasonDialog, StateTag } from '../../components/work'
import { amount, money, time } from '../../lib/format'
import { problemKind, problemState } from '../../lib/labels'

/** /supplier/problems: PRODUCT.md S-5. Accept or dispute in 24 hours; without an answer the household gets the refund. */
export default function ProblemsPage() {
  const query = useSupplierProblems()
  return (
    <Page title="Problems" lead="What households reported after a delivery. Without your answer in time, the household gets the refund by itself.">
      <Loaded query={query}>
        {(problems) => {
          const open = problems.filter((x) => x.canAnswer)
          const rest = problems.filter((x) => !x.canAnswer)
          if (problems.length === 0) return <EmptyState title="No problems">When a household reports one, it is here and in your notifications.</EmptyState>
          return (
            <div className="space-y-8 lg:space-y-10">
              <Section title="To answer">
                {open.length > 0 ? (
                  <ul className="grid gap-3 lg:grid-cols-2">
                    {open.map((x) => (
                      <li key={x.id}>
                        <ProblemCard problem={x} />
                      </li>
                    ))}
                  </ul>
                ) : (
                  <p className="text-muted">Nothing to answer.</p>
                )}
              </Section>
              {rest.length > 0 && (
                <Section title="Answered">
                  <ul className="grid gap-3 lg:grid-cols-2">
                    {rest.map((x) => (
                      <li key={x.id}>
                        <ProblemCard problem={x} />
                      </li>
                    ))}
                  </ul>
                </Section>
              )}
            </div>
          )
        }}
      </Loaded>
    </Page>
  )
}

function ProblemCard({ problem: x }: { problem: SupplierProblem }) {
  const answer = useAnswerProblem(x.id)
  const toast = useToast()
  const [open, setOpen] = useState<'accept' | 'dispute' | null>(null)
  const unit = x.product.unit
  return (
    <Card>
      <div className="flex flex-wrap items-start justify-between gap-2">
        <p className="text-lg font-semibold">
          {x.product.name}: {problemKind[x.kind].toLowerCase()}
        </p>
        <StateTag state={problemState[x.state]} />
      </div>
      <p className="mt-1 text-[15px] break-words">“{x.text}”</p>
      <div className="mt-3">
        <Facts
          items={[
            { label: 'Household', value: x.household },
            { label: 'Amount', value: amount(x.quantity, unit) },
            ...(x.canAnswer || x.state === 'open' ? [{ label: 'Refund', value: `${money(x.refundIfAccepted)} if you accept` }] : []),
            ...(x.state === 'accepted' ? [{ label: 'Refunded', value: money(x.refundIfAccepted) }] : []),
            ...(x.canAnswer ? [{ label: 'Answer by', value: time(x.answerUntil) }] : []),
            ...(x.reason ? [{ label: 'Your reason', value: x.reason }] : []),
            ...(x.decision ? [{ label: 'Decision', value: x.decision }] : []),
          ]}
        />
      </div>
      {x.canAnswer && (
        <div className="mt-4 flex flex-wrap gap-2">
          <Button kind="primary" onClick={() => setOpen('accept')}>
            Accept
          </Button>
          <Button onClick={() => setOpen('dispute')}>Dispute</Button>
        </div>
      )}
      {!open && <ActionError error={answer.error} />}
      {open === 'accept' && (
        <ConfirmDialog
          title="Accept the problem?"
          confirm={`Accept and refund ${money(x.refundIfAccepted)}`}
          busy={answer.isPending}
          error={answer.error}
          onClose={() => setOpen(null)}
          onConfirm={() =>
            answer.mutate(
              { accept: true, reason: null },
              {
                onSuccess: () => (toast({ text: 'Accepted. The household gets the refund.' }), setOpen(null)),
              },
            )
          }
        >
          <p>
            The household gets {money(x.refundIfAccepted)} back for {amount(x.quantity, unit)}. It comes off your payout of this order.
          </p>
        </ConfirmDialog>
      )}
      {open === 'dispute' && (
        <ReasonDialog
          title="Dispute the problem"
          label="Why you do not agree"
          hint="The household and the admin read it. The admin decides within 7 days."
          confirm="Dispute"
          busy={answer.isPending}
          error={answer.error}
          onClose={() => setOpen(null)}
          onConfirm={(reason) =>
            answer.mutate(
              { accept: false, reason },
              {
                onSuccess: () => (toast({ text: 'Disputed. The admin decides.' }), setOpen(null)),
              },
            )
          }
        />
      )}
    </Card>
  )
}
