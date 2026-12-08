import { Button } from './ui'

/**
 * The one-time recovery code (M-1): shown once after sign-up, joining by invitation, recovering or making a new one.
 * The server never shows it again, so the person prints it or writes it down before going on.
 */
export function RecoveryCodeNotice({ code, onSaved }: { code: string; onSaved: () => void }) {
  return (
    <section aria-labelledby="recovery-code-title" className="space-y-4 rounded-xl border-2 border-accent bg-accent-soft p-4 sm:p-5">
      <div className="space-y-1">
        <h2 id="recovery-code-title" className="text-lg font-semibold">
          Your recovery code
        </h2>
        <p className="text-[15px]">
          If you forget your password, this code and your email let you set a new one yourself. We show it only now: print it or write it down, and keep it
          somewhere safe.
        </p>
      </div>
      <p className="rounded-lg bg-surface px-4 py-3 text-center font-mono text-2xl font-semibold tracking-wider break-all select-all sm:text-3xl">{code}</p>
      <div className="flex flex-wrap gap-2 print:hidden">
        <Button icon="print" onClick={() => window.print()}>
          Print
        </Button>
        <Button kind="primary" onClick={onSaved}>
          I saved it
        </Button>
      </div>
    </section>
  )
}
