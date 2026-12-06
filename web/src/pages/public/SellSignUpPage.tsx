import { useState, type FormEvent } from 'react'
import { Navigate, useNavigate } from 'react-router'
import { useSellTerms, useSupplierSignUp } from '../../api/account'
import type { SupplierTerms } from '../../api/types'
import { ApiError } from '../../api/client'
import { Checkbox, fieldError, TextField } from '../../components/forms'
import { emptyProfile, ProfileFields, profileProblem, type ProfileDraft } from '../../components/supplier/ProfileFields'
import { Actions, Button, Loaded, Notice, Page, Section } from '../../components/ui'
import { rate } from '../../components/work'
import { useMe } from '../../layouts/AppShell'
import { categoryName, missedAndLate } from '../../lib/labels'

/** Fields of the first step, so that a refusal of the server sends the person back to the right one. */
const firstStep = ['companyName', 'companyCode', 'contact', 'phone', 'email', 'password', 'categories', 'areaIds', 'door', 'pickupPoints']

/**
 * /sell/sign-up: PRODUCT.md S-1.1 to S-1.4. Step 1 the company and how it delivers, step 2 the terms that follow from it
 * (commission of the chosen categories, plans, payout, refunds, suspension). After "Accept and start" the supplier is signed in and lands on Auctions.
 */
export default function SellSignUpPage() {
  const { user } = useMe()
  const terms = useSellTerms()
  const signUp = useSupplierSignUp()
  const navigate = useNavigate()
  const [draft, setDraft] = useState<ProfileDraft>(emptyProfile)
  const [companyCode, setCompanyCode] = useState('')
  const [password, setPassword] = useState('')
  const [step, setStep] = useState<1 | 2>(1)
  const [accepted, setAccepted] = useState(false)

  if (user && !signUp.isSuccess) return <Navigate replace to={user.role === 'supplier' ? '/supplier' : '/'} />

  const free = terms.data?.plans?.find((x) => x.plan === 'free')
  const problem = profileProblem(draft)

  function next(e: FormEvent) {
    e.preventDefault()
    if (problem) return
    setStep(2)
    window.scrollTo(0, 0)
  }

  function send() {
    signUp.mutate(
      {
        ...draft,
        companyName: draft.companyName.trim(),
        contact: draft.contact.trim(),
        phone: draft.phone.trim(),
        email: draft.email.trim(),
        companyCode: companyCode.trim(),
        password,
        acceptTerms: true,
      },
      {
        onSuccess: () => void navigate('/supplier', { replace: true }),
        onError: (error) => {
          // A field of step 1 was refused (code in use, email in use, too many areas): back to it, with the sentence at the field.
          const fields = error instanceof ApiError ? Object.keys(error.problem?.errors ?? {}) : []
          const code = error instanceof ApiError ? error.code : null
          if (fields.some((f) => firstStep.some((x) => f.startsWith(x))) || code === 'emailInUse' || code === 'companyCodeInUse' || code === 'planLimit') setStep(1)
        },
      },
    )
  }

  const codeInUse = signUp.error instanceof ApiError && signUp.error.code === 'companyCodeInUse' ? signUp.error.problem?.detail ?? undefined : undefined
  const emailInUse = signUp.error instanceof ApiError && signUp.error.code === 'emailInUse' ? signUp.error.problem?.detail ?? undefined : undefined

  return (
    <Page title={step === 1 ? 'Sign up as a supplier' : 'The terms'} narrow back={step === 1 ? { to: '/sell', label: 'Sell on Ertad' } : undefined} lead={`Step ${step} of 2`}>
      {step === 1 ? (
        <form onSubmit={next} className="space-y-8">
          <ProfileFields value={draft} onChange={setDraft} error={signUp.error} areaLimit={free?.areas ?? null} />
          {emailInUse && <p className="-mt-6 text-sm text-bad">{emailInUse}</p>}
          <fieldset className="grid gap-4 sm:grid-cols-2">
            <legend className="mb-3 text-xl font-semibold">Identification and password</legend>
            <TextField
              label="Identification code"
              inputMode="numeric"
              required
              maxLength={9}
              value={companyCode}
              onChange={setCompanyCode}
              check={(x) => (/^\d{9}$/.test(x.trim()) ? '' : 'Exactly 9 digits.')}
              hint="The Georgian identification code of the company, 9 digits. It cannot be changed later."
              error={codeInUse ?? fieldError(signUp.error, 'companyCode')}
            />
            <TextField
              label="Password"
              type="password"
              required
              maxLength={200}
              autoComplete="new-password"
              value={password}
              onChange={setPassword}
              check={(x) => (x.length >= 10 ? '' : 'At least 10 characters.')}
              hint="At least 10 characters."
              error={fieldError(signUp.error, 'password')}
            />
          </fieldset>
          <Actions error={signUp.error && step === 1 && !codeInUse && !emailInUse ? signUp.error : undefined}>
            <Button type="submit" kind="primary" disabled={Boolean(problem)}>
              See the terms
            </Button>
          </Actions>
          {problem && <p className="-mt-6 text-sm text-muted">{problem}</p>}
        </form>
      ) : (
        <Loaded query={terms}>
          {(x) => (
            <div className="space-y-8">
              <Terms terms={x} chosen={draft.categories} />
              <div>
                <Checkbox checked={accepted} onChange={setAccepted}>
                  I accept these terms
                </Checkbox>
                <Actions error={signUp.error}>
                  <Button kind="primary" busy={signUp.isPending} disabled={!accepted} onClick={send}>
                    Accept and start
                  </Button>
                  <Button onClick={() => setStep(1)}>Back to step 1</Button>
                </Actions>
              </div>
            </div>
          )}
        </Loaded>
      )}
    </Page>
  )
}

/** S-1.3: what follows for this supplier, before it accepts. */
function Terms({ terms, chosen }: { terms: SupplierTerms; chosen: string[] }) {
  const categories = terms.categories.filter((x) => chosen.includes(x.category))
  return (
    <>
      <Section title="Commission" hint="Taken out of your payout. Your bid is the all-inclusive price households pay.">
        {terms.commissionOn ? (
          <ul className="divide-y divide-line rounded-xl border border-line bg-surface">
            {categories.map((c) => (
              <li key={c.category} className="flex justify-between gap-4 px-4 py-2.5">
                <span>{categoryName[c.category]}</span>
                <span className="tabular-nums">{rate(c.commissionPercent)}</span>
              </li>
            ))}
          </ul>
        ) : (
          <p>No commission at the moment.</p>
        )}
      </Section>
      {terms.plans && (
        <Section title="Plans" hint="You start on Free. Pro can be chosen later under Money.">
          <ul className="space-y-1.5">
            {terms.plans.map((p) => (
              <li key={p.plan}>{p.text}</li>
            ))}
          </ul>
        </Section>
      )}
      <Section title="Payout">
        <p>{terms.payoutText}</p>
        <Notice>Before your first bid you connect a payout account of the test provider. Test payment: no real money.</Notice>
      </Section>
      <Section title="Money back to households">
        <ul className="list-disc space-y-1.5 pl-5">
          {terms.refundRules.map((x) => (
            <li key={x}>{x}</li>
          ))}
        </ul>
      </Section>
      <Section title="Suspension">
        <ul className="list-disc space-y-1.5 pl-5">
          {[...terms.thresholds, ...missedAndLate].map((x) => (
            <li key={x}>{x}</li>
          ))}
        </ul>
      </Section>
    </>
  )
}
