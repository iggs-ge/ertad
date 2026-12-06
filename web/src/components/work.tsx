import { useEffect, useState, type FormEvent, type ReactNode } from 'react'
import { useSearchParams } from 'react-router'
import type { Day, Tone } from '../api/types'
import { day } from '../lib/format'
import { repeats } from '../lib/labels'
import { TextArea, TextField } from './forms'
import { Actions, Button, Dialog, Tag } from './ui'

// Small parts that the pages of suppliers and of the admin share.

/** An empty field is `null` in the contract. */
export const orNull = (text: string) => text.trim() || null

/** "1 household", "3 households" */
export const count = (value: number, one: string, many = `${one}s`) => `${value} ${value === 1 ? one : many}`

/** Left out when `status`, shown beside it, starts with the same words. */
export const StateTag = ({ state, status }: { state: { label: string; tone: Tone }; status?: { text: string } }) =>
  status && repeats(state, status.text) ? null : <Tag tone={state.tone}>{state.label}</Tag>

/** A filter in the address, so that "back" and a reload keep it. Empty = not in the address. */
export function useFilter() {
  const [params, setParams] = useSearchParams()
  return {
    get: (name: string) => params.get(name) ?? '',
    set: (name: string, value: string) =>
      setParams(
        (old) => {
          const next = new URLSearchParams(old)
          if (value) next.set(name, value)
          else next.delete(name)
          return next
        },
        { replace: true },
      ),
  }
}

/** "Tue 1 Dec to Thu 31 Dec 2026" */
export const periodText = (from: Day, to: Day | null) =>
  to ? `${day(from)}${from.slice(0, 4) === to.slice(0, 4) ? '' : ` ${from.slice(0, 4)}`} to ${day(to)} ${to.slice(0, 4)}` : `From ${day(from)} ${from.slice(0, 4)}`

/**
 * From and to, for money and numbers. The server says which days it used when nothing is chosen.
 * The fields write dates as the browser does (12/01/2026), so the days stand below as Ertad writes them.
 */
export function Period({ from, to, onChange }: { from: Day; to: Day | null; onChange: (name: 'from' | 'to', day: Day) => void }) {
  return (
    <div className="max-w-md space-y-1.5">
      <div className="grid grid-cols-2 gap-3">
        <TextField label="From" type="date" value={from} max={to ?? undefined} onChange={(x) => onChange('from', x)} />
        <TextField label="To" type="date" value={to ?? ''} min={from} onChange={(x) => onChange('to', x)} />
      </div>
      <p className="text-[15px]">{periodText(from, to)}</p>
    </div>
  )
}

export function CopyButton({ value, children, kind }: { value: string; children: string; kind?: 'primary' | 'secondary' }) {
  const [copied, setCopied] = useState(false)
  useEffect(() => {
    if (!copied) return
    const timer = setTimeout(() => setCopied(false), 3000)
    return () => clearTimeout(timer)
  }, [copied])
  return (
    <Button kind={kind} icon={copied ? 'check' : 'copy'} onClick={() => void navigator.clipboard.writeText(value).then(() => setCopied(true))}>
      <span aria-live="polite">{copied ? 'Copied' : children}</span>
    </Button>
  )
}

/** Something that needs a written reason. */
export function ReasonDialog({
  title,
  label = 'Reason',
  hint,
  confirm,
  danger = false,
  busy,
  error,
  onConfirm,
  onClose,
  children,
}: {
  title: string
  label?: string
  hint?: string
  confirm: string
  danger?: boolean
  busy: boolean
  error: unknown
  onConfirm: (reason: string) => void
  onClose: () => void
  children?: ReactNode
}) {
  const [reason, setReason] = useState('')
  function submit(e: FormEvent) {
    e.preventDefault()
    onConfirm(reason.trim())
  }
  return (
    <Dialog title={title} onClose={onClose}>
      <form onSubmit={submit} className="space-y-4">
        {children}
        <TextArea label={label} hint={hint} rows={3} maxLength={300} required value={reason} onChange={setReason} />
        <Actions error={error}>
          <Button type="submit" kind={danger ? 'danger' : 'primary'} busy={busy}>
            {confirm}
          </Button>
          <Button onClick={onClose}>Back</Button>
        </Actions>
      </form>
    </Dialog>
  )
}

/** A rate of the contract, where 5 means 5 %. */
export const rate = (value: number) => `${value.toLocaleString('en-US', { maximumFractionDigits: 2 })}\u00a0%`
