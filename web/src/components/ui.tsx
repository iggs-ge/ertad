import type { UseQueryResult } from '@tanstack/react-query'
import { Component, createContext, useContext, useEffect, useId, useRef, useState, type ButtonHTMLAttributes, type ReactNode } from 'react'
import { Link, useLocation, type LinkProps } from 'react-router'
import { ApiError, NetworkError } from '../api/client'
import type { Day, Product, Status, Tone } from '../api/types'
import { opensDay } from '../lib/format'
import { Icon, type IconName } from './icons'

// ---- buttons and links ----

/** primary: the one thing to do here, once per view. secondary: everything else. plain: in a row of small actions. danger: takes something away. */
type ButtonKind = 'primary' | 'secondary' | 'plain' | 'danger'

const buttonBase =
  'inline-flex min-h-11 items-center justify-center gap-2 rounded-lg text-center font-medium leading-tight transition-colors duration-150 disabled:cursor-not-allowed disabled:opacity-50'
const buttonKinds: Record<ButtonKind, string> = {
  primary: 'bg-accent px-5 py-2 text-on-accent enabled:hover:bg-accent-press [a&]:hover:bg-accent-press',
  secondary: 'border border-edge bg-surface px-4 py-2 text-ink enabled:hover:bg-well [a&]:hover:bg-well',
  plain: 'px-2 py-1 text-accent underline-offset-4 hover:underline',
  danger: 'border border-bad bg-surface px-4 py-2 text-bad enabled:hover:bg-bad-soft',
}

/** For the few links that are not routes of the app (tel:, mailto:, print). */
export const buttonClass = (kind: ButtonKind = 'secondary') => `${buttonBase} ${buttonKinds[kind]}`

export function Button({
  kind = 'secondary',
  busy = false,
  icon,
  className = '',
  disabled,
  children,
  ...rest
}: ButtonHTMLAttributes<HTMLButtonElement> & {
  kind?: ButtonKind
  busy?: boolean
  icon?: IconName
}) {
  return (
    <button type="button" disabled={disabled || busy} aria-busy={busy || undefined} data-kind={kind} className={`${buttonClass(kind)} ${className}`} {...rest}>
      {busy ? <Spinner /> : icon && <Icon name={icon} />}
      {children}
    </button>
  )
}

export function ButtonLink({ kind = 'secondary', icon, className = '', children, ...rest }: LinkProps & { kind?: ButtonKind; icon?: IconName }) {
  return (
    <Link data-kind={kind} className={`${buttonClass(kind)} ${className}`} {...rest}>
      {icon && <Icon name={icon} />}
      {children}
    </Link>
  )
}

export function IconButton({
  icon,
  label,
  className = '',
  ...rest
}: ButtonHTMLAttributes<HTMLButtonElement> & {
  icon: IconName
  label: string
}) {
  return (
    <button
      type="button"
      aria-label={label}
      title={label}
      className={`grid size-11 shrink-0 place-items-center rounded-lg text-muted transition-colors duration-150 enabled:hover:bg-well enabled:hover:text-ink disabled:opacity-50 ${className}`}
      {...rest}
    >
      <Icon name={icon} />
    </button>
  )
}

export const linkClass = 'text-accent underline decoration-accent/40 underline-offset-4 hover:decoration-accent'

const Spinner = () => <span aria-hidden="true" className="size-4 animate-spin rounded-full border-2 border-current border-r-transparent" />

// ---- page structure ----

/** `narrow` for reading and forms: everything a member answers. Wide for lists of cards and for the operator. */
/** The way back of the page, for a thing on it that is not there (ErrorState). */
const PageBack = createContext<{ to: string; label: string } | undefined>(undefined)

export function Page({
  title,
  lead,
  actions,
  back,
  narrow = false,
  children,
}: {
  title: string
  lead?: ReactNode
  actions?: ReactNode
  back?: { to: string; label: string }
  narrow?: boolean
  children: ReactNode
}) {
  useEffect(() => {
    document.title = `${title} – Ertad`
  }, [title])
  return (
    <div className={narrow ? 'mx-auto max-w-2xl' : undefined}>
      <header className="mb-5 lg:mb-7">
        {back && (
          <Link to={back.to} className="-ml-1 mb-1 inline-flex min-h-11 items-center gap-1 pr-2 text-sm font-medium text-accent hover:underline">
            <Icon name="back" className="size-4" />
            {back.label}
          </Link>
        )}
        <div className="flex flex-wrap items-center justify-between gap-x-6 gap-y-3">
          <h1 className="min-w-0 text-[1.625rem] leading-tight font-semibold tracking-[-0.015em] wrap-anywhere lg:text-[2rem]">{title}</h1>
          {actions && <div className="flex flex-wrap gap-2">{actions}</div>}
        </div>
        {lead && <div className="mt-1.5 max-w-[65ch] text-muted">{lead}</div>}
      </header>
      <PageBack value={back}>
        <div className="space-y-8 lg:space-y-10">
          <ErrorBoundary>{children}</ErrorBoundary>
        </div>
      </PageBack>
    </div>
  )
}

export function Section({ title, hint, actions, children }: { title: string; hint?: ReactNode; actions?: ReactNode; children: ReactNode }) {
  const id = useId()
  return (
    <section aria-labelledby={id}>
      <div className="mb-3 flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1">
        <div className="min-w-0">
          <h2 id={id} className="text-xl leading-snug font-semibold">
            {title}
          </h2>
          {hint && <p className="mt-0.5 max-w-[65ch] text-sm text-muted">{hint}</p>}
        </div>
        {actions}
      </div>
      {children}
    </section>
  )
}

/** A thing of its own: a group, an order, a form. Text does not need a card, and a card never lies in a card. */
export function Card({ children, className = 'p-4 sm:p-5' }: { children: ReactNode; className?: string }) {
  return <div className={`rounded-xl border border-line bg-surface ${className}`}>{children}</div>
}

/** Rows on one surface. Each child is a <li>; `rowClass` gives it the usual space. `across`: two or three short ones stand side by side at a desk. */
export function RowList({ across = false, children }: { across?: boolean; children: ReactNode }) {
  return (
    <ul className={`divide-line rounded-xl border border-line bg-surface ${across ? 'divide-y lg:flex lg:divide-x lg:divide-y-0 lg:*:flex-1' : 'divide-y'}`}>
      {children}
    </ul>
  )
}

export const rowClass = 'px-4 py-3.5 sm:px-5'

/** A row that leads somewhere. */
export function LinkRow({ to, children }: { to: string; children: ReactNode }) {
  return (
    <li>
      <Link to={to} className={`flex h-full min-h-14 items-center gap-3 rounded-xl transition-colors duration-150 hover:bg-well/60 ${rowClass}`}>
        <span className="min-w-0 flex-1">{children}</span>
        <Icon name="next" className="size-4 text-muted" />
      </Link>
    </li>
  )
}

/** Names and values: "Pickup point  The Blue Door". Small print of a page, not its main number. */
export function Facts({ items }: { items: { label: string; value: ReactNode }[] }) {
  return (
    <dl className="grid grid-cols-[minmax(6.5rem,auto)_minmax(0,1fr)] gap-x-5 gap-y-2">
      {items.map((x) => (
        <div key={x.label} className="contents">
          <dt className="text-muted">{x.label}</dt>
          <dd className="min-w-0 wrap-anywhere">{x.value}</dd>
        </div>
      ))}
    </dl>
  )
}

/** A sum: lines, and the amount to pay below. Values stand under each other. */
/** `total` left out when the same number already leads the page (no number twice on one screen). */
export function Sum({ lines, total }: { lines: { label: ReactNode; value: ReactNode }[]; total?: { label: string; value: ReactNode } }) {
  return (
    <dl className="tabular-nums">
      {lines.map((x, i) => (
        <div key={i} className="flex justify-between gap-4 py-1 text-muted">
          <dt className="min-w-0">{x.label}</dt>
          <dd className="shrink-0">{x.value}</dd>
        </div>
      ))}
      {total && (
        <div className="mt-1.5 flex items-baseline justify-between gap-4 border-t border-line pt-2.5 font-semibold">
          <dt>{total.label}</dt>
          <dd className="text-xl">{total.value}</dd>
        </div>
      )}
    </dl>
  )
}

/** Wide tables scroll inside their frame, never the page. Give cells `cellClass`. */
export function Table({ label, head, children }: { label: string; head: { text: string; right?: boolean }[]; children: ReactNode }) {
  return (
    // Focusable, so that the keyboard can scroll it.
    // eslint-disable-next-line jsx-a11y/no-noninteractive-tabindex
    <div role="region" aria-label={label} tabIndex={0} className="relative overflow-x-auto rounded-xl border border-line bg-surface">
      <table className="w-full text-left text-sm">
        <thead className="border-b border-line text-muted">
          <tr>
            {head.map((x) => (
              <th key={x.text} scope="col" className={`px-4 py-2.5 font-medium whitespace-nowrap ${x.right ? 'text-right' : ''}`}>
                {x.text}
              </th>
            ))}
          </tr>
        </thead>
        <tbody className="divide-y divide-line">{children}</tbody>
      </table>
    </div>
  )
}

export const cellClass = 'px-4 py-3 align-top'
export const numberCellClass = `${cellClass} text-right tabular-nums whitespace-nowrap`

// ---- states ----

const toneText: Record<Tone, string> = {
  neutral: 'text-muted',
  good: 'text-good',
  warn: 'text-warn',
  bad: 'text-bad',
}
const toneSoft: Record<Tone, string> = {
  neutral: 'bg-well',
  good: 'bg-good-soft',
  warn: 'bg-warn-soft',
  bad: 'bg-bad-soft',
}
const toneIcon: Record<Tone, IconName> = {
  neutral: 'clock',
  good: 'check',
  warn: 'warning',
  bad: 'close',
}

/** One or two words: the state of a thing in a list. Always icon plus words. */
export function Tag({ tone = 'neutral', icon = toneIcon[tone], children }: { tone?: Tone; icon?: IconName; children: ReactNode }) {
  return (
    <span className={`inline-flex items-center gap-1 rounded-md py-0.5 pr-2 pl-1.5 text-sm font-medium whitespace-nowrap ${toneSoft[tone]} ${toneText[tone]}`}>
      <Icon name={icon} className="size-3.5" />
      {children}
    </span>
  )
}

/** The sentence of the server: bound or not, and what happens if the person does nothing (G-3). Shown whole, never cut. */
export function StatusText({ status }: { status: Status }) {
  return (
    <p className="flex gap-2 text-[15px]">
      <Icon name={toneIcon[status.tone]} className={`mt-0.5 size-4.5 ${toneText[status.tone]}`} />
      <span className="min-w-0">{status.text}</span>
    </p>
  )
}

/** Something the person has to know on this page. */
export function Notice({
  tone = 'neutral',
  icon = tone === 'neutral' ? 'info' : toneIcon[tone],
  title,
  actions,
  children,
}: {
  tone?: Tone
  icon?: IconName
  title?: string
  actions?: ReactNode
  children?: ReactNode
}) {
  return (
    <div className={`flex gap-3 rounded-xl px-4 py-3.5 ${toneSoft[tone]}`}>
      <Icon name={icon} className={`mt-0.5 ${toneText[tone]}`} />
      <div className="min-w-0 space-y-1">
        {title && <p className="font-semibold">{title}</p>}
        {children && <div className="text-[15px]">{children}</div>}
        {actions && <div className="flex flex-wrap gap-2 pt-2">{actions}</div>}
      </div>
    </div>
  )
}

/**
 * What needs this person now, with its deadline and the one button that leads there. The first thing on Home, on Today, on the page of a group
 * and on the supplier link. At most two on a page.
 */
export function Due({ title, code, deadline, action, children }: { title: string; code?: string | null; deadline?: string; action?: ReactNode; children?: ReactNode }) {
  return (
    <div className="flex flex-wrap items-center justify-between gap-x-6 gap-y-4 rounded-xl border-2 border-accent bg-accent-soft p-4 sm:p-5">
      <div className="min-w-0 flex-1 basis-72 space-y-1">
        <p className="text-lg leading-snug font-semibold">{title}</p>
        {/* M-2.1: a code is a chip under the sentence, never its end. */}
        {code && (
          <p className="pt-1">
            <CodeChip code={code} label="Your code" />
          </p>
        )}
        {deadline && (
          <p className="flex items-center gap-1.5">
            <Icon name="clock" className="size-4.5" />
            {deadline}
          </p>
        )}
        {children && <div className="text-[15px]">{children}</div>}
      </div>
      {action && <div className="flex gap-2 max-sm:w-full max-sm:flex-col">{action}</div>}
    </div>
  )
}

// ---- loading, empty, error ----

/** Says why it is empty and gives the next step (G-1). */
export function EmptyState({ title, children, action }: { title: string; children?: ReactNode; action?: ReactNode }) {
  return (
    <div className="rounded-xl border border-dashed border-edge/60 px-5 py-8 sm:px-8">
      <p className="text-lg font-semibold">{title}</p>
      {children && <div className="mt-1 max-w-[56ch] text-muted">{children}</div>}
      {action && <div className="mt-4 flex flex-wrap gap-2">{action}</div>}
    </div>
  )
}

export function Skeleton({ rows = 3 }: { rows?: number }) {
  return (
    <div role="status" className="space-y-3">
      <span className="sr-only">Loading…</span>
      {Array.from({ length: rows }, (_, i) => (
        <div key={i} className="animate-pulse space-y-3 rounded-xl border border-line bg-surface p-5">
          <div className="h-4 w-2/5 rounded bg-well" />
          <div className="h-4 w-4/5 rounded bg-well" />
        </div>
      ))}
    </div>
  )
}

export function errorText(error: unknown): string {
  // Only a failed request means the app does not answer. A TypeError while drawing a page is a mistake in the page, not the network.
  if (error instanceof NetworkError || (error instanceof ApiError && error.status === 502)) return 'Ertad does not answer. Check that the app is running, then try again.'
  if (error instanceof ApiError) {
    // Wrong input is shown at its field; this is for what has no field of its own.
    const errors = Object.values(error.problem?.errors ?? {}).flat()
    if (errors.length > 0) return errors.join(' ')
    return error.problem?.detail ?? `The server answered with an error (${error.status}). Try again in a moment.`
  }
  return 'Something went wrong on this page. Load it again.'
}

/** A page that could not be loaded, or a thing that does not exist (any more): then one sentence and the way back of the page. */
export function ErrorState({ error, onRetry }: { error: unknown; onRetry?: () => void }) {
  const gone = error instanceof ApiError && error.status === 404
  // 5.2 walk: a checkout or order link opened while signed out answers 401; "Try again" would only fail again, signing in brings the person back here.
  const signedOut = error instanceof ApiError && error.status === 401
  const { pathname, search } = useLocation()
  // Not an answer of the server: the page itself broke while drawing it (a fault in the code, not the connection).
  const broken = !(error instanceof ApiError || error instanceof NetworkError)
  const back = useContext(PageBack)
  return (
    <div role="alert" className="rounded-xl border border-line bg-surface px-5 py-8 sm:px-8">
      <h2 className="text-lg font-semibold">{gone ? 'This is not here, or not any more.' : broken ? 'Something went wrong on this page' : 'This could not be loaded'}</h2>
      {!gone && (
        <p className="mt-1 max-w-[56ch] text-muted">{broken ? 'It is a fault of this page, not of your connection. Try again, or go back.' : errorText(error)}</p>
      )}
      <div className="mt-4">
        {gone ? (
          <ButtonLink to={back?.to ?? '/'}>{back ? `Back to ${back.label}` : 'Go to the start'}</ButtonLink>
        ) : signedOut ? (
          <ButtonLink kind="primary" to={`/sign-in?to=${encodeURIComponent(pathname + search)}`}>
            Sign in
          </ButtonLink>
        ) : (
          onRetry && (
            <Button kind="primary" onClick={onRetry}>
              Try again
            </Button>
          )
        )}
      </div>
    </div>
  )
}

/**
 * A part that breaks while drawing must not take the menu, the page title or the way back with it. Give it the path as `key`,
 * so that the next page starts fresh. React logs the error itself (console.error).
 */
export class ErrorBoundary extends Component<{ children: ReactNode }, { error: unknown }> {
  state = { error: null }
  static getDerivedStateFromError(error: unknown) {
    return { error }
  }
  render() {
    return this.state.error ? <ErrorState error={this.state.error} onRetry={() => window.location.reload()} /> : this.props.children
  }
}

/** What went wrong with a change. Stands next to the button. After a 409 it says what is true now, and the page has loaded again. */
export function ActionError({ error }: { error: unknown }) {
  if (!error) return null
  return (
    <p role="alert" className="flex gap-2 text-[15px] text-bad">
      <Icon name="warning" className="mt-0.5 size-4.5" />
      <span className="min-w-0">{errorText(error)}</span>
    </p>
  )
}

/** Shows a query: skeleton, error with "Try again", or the data (kept on the screen while it refreshes). */
export function Loaded<T>({ query, rows, children }: { query: UseQueryResult<T>; rows?: number; children: (data: T) => ReactNode }) {
  if (query.data === undefined) {
    return query.isError ? <ErrorState error={query.error} onRetry={() => void query.refetch()} /> : <Skeleton rows={rows} />
  }
  return (
    <>
      {query.isError && (
        <div className="mb-4">
          <Notice tone="warn" actions={<Button onClick={() => void query.refetch()}>Try again</Button>}>
            This may be old. The newest state could not be loaded.
          </Notice>
        </div>
      )}
      <div className={query.isPlaceholderData ? 'opacity-60 transition-opacity' : undefined}>{children(query.data)}</div>
    </>
  )
}

// ---- dialog ----

/** On a phone it comes up from the bottom, where the thumb is. Escape, the cross and a click beside it close it. */
export function Dialog({ title, onClose, wide = false, children }: { title: string; onClose: () => void; wide?: boolean; children: ReactNode }) {
  const ref = useRef<HTMLDialogElement>(null)
  const id = useId()

  useEffect(() => {
    const dialog = ref.current
    if (dialog && !dialog.open) dialog.showModal()
  }, [])

  return (
    // The keyboard has Escape and the cross.
    // eslint-disable-next-line jsx-a11y/no-noninteractive-element-interactions, jsx-a11y/click-events-have-key-events
    <dialog
      ref={ref}
      aria-labelledby={id}
      onClose={onClose}
      onClick={(e) => e.target === e.currentTarget && ref.current?.close()}
      className={`mx-0 mt-auto mb-0 max-h-[calc(100dvh-3rem)] w-full max-w-none animate-rise overflow-y-auto overscroll-contain rounded-t-2xl bg-surface text-left font-normal whitespace-normal text-ink shadow-float sm:m-auto sm:max-h-[calc(100dvh-4rem)] sm:w-[calc(100vw-3rem)] sm:animate-appear sm:rounded-2xl ${wide ? 'sm:max-w-3xl' : 'sm:max-w-lg'}`}
    >
      <div className="p-5 pb-[max(1.25rem,env(safe-area-inset-bottom))] sm:p-6">
        <div className="mb-4 flex items-start justify-between gap-4">
          <h2 id={id} className="pt-1.5 text-xl leading-snug font-semibold">
            {title}
          </h2>
          <IconButton icon="close" label="Close" className="-mt-0.5 -mr-2" onClick={() => ref.current?.close()} />
        </div>
        {children}
      </div>
    </dialog>
  )
}

/** The last line of a form or dialog. On a phone the buttons are as wide as the page, the main one first. */
export function Actions({ error, children }: { error?: unknown; children: ReactNode }) {
  return (
    <div className="mt-6 space-y-3">
      <ActionError error={error} />
      <div className="flex flex-col gap-2 sm:flex-row sm:flex-wrap">{children}</div>
    </div>
  )
}

/** Says what will happen, and the button says it again: "Leave the group", never "OK". */
export function ConfirmDialog({
  title,
  confirm,
  cancel = 'Back',
  danger = false,
  busy,
  error,
  onConfirm,
  onClose,
  children,
}: {
  title: string
  confirm: string
  cancel?: string
  danger?: boolean
  busy: boolean
  error: unknown
  onConfirm: () => void
  onClose: () => void
  children?: ReactNode
}) {
  return (
    <Dialog title={title} onClose={onClose}>
      <div className="space-y-2">{children}</div>
      <Actions error={error}>
        <Button kind={danger ? 'danger' : 'primary'} busy={busy} onClick={onConfirm}>
          {confirm}
        </Button>
        <Button onClick={onClose}>{cancel}</Button>
      </Actions>
    </Dialog>
  )
}

// ---- chips (v5): a short fact on a thing. Never a button. ----

/** A seasonal event: its name, or "Opens on 1 Sep" while it is closed. Vine colour, always with the words. */
export function SeasonChip({ children }: { children: ReactNode }) {
  return (
    <span className="inline-flex min-h-7 items-center gap-1.5 rounded-full bg-season-soft px-2.5 text-sm font-medium text-season">
      <Icon name="leaf" className="size-3.5" />
      {children}
    </span>
  )
}

/**
 * The season of a product (7.9): "New Year feast" while it is open, "Firewood and gas: opens on 1 Sep" before; an event named as the
 * product itself ("Bottled water") is not named again. Nothing for an all-year product.
 */
export function ProductSeason({ product, today }: { product: Product; today: Day | undefined }) {
  const { season } = product
  if (!season) return null
  const own = season.name === product.name
  if (season.open || !season.opensOn) return own ? null : <SeasonChip>{season.name}</SeasonChip>
  const opens = opensDay(season.opensOn, today)
  return <SeasonChip>{own ? `Opens on ${opens}` : `${season.name}: opens on ${opens}`}</SeasonChip>
}

/** A service window: "Sat 19 Dec, 10:00–14:00". */
export function WindowChip({ children }: { children: ReactNode }) {
  return (
    <span className="inline-flex min-h-7 items-center gap-1.5 rounded-full border border-line bg-well px-2.5 text-sm font-medium">
      <Icon name="clock" className="size-3.5 text-muted" />
      {children}
    </span>
  )
}

/** A code to read out at the door (collect, captain, hand-on): large digits in two groups of three, with what it is for. */
export function CodeChip({ code, label }: { code: string; label: string }) {
  const spaced = code.length === 6 ? `${code.slice(0, 3)} ${code.slice(3)}` : code
  return (
    <span className="inline-flex min-h-9 items-center gap-2 rounded-full bg-wall py-1 pr-3.5 pl-3 text-on-wall">
      <span className="text-sm text-on-wall-soft">{label}</span>
      <span className="text-lg font-semibold tracking-wide tabular-nums">{spaced}</span>
    </span>
  )
}

// ---- long lists: the first part, then "Show more" (G-13) ----

/**
 * G-13: a long list shows its first `first` items and a "Show n more" button under them. The rest opens in place, and the keyboard
 * lands on the first new item (the element at index `first` of `list`, its first link or button), so no one starts over at the top.
 */
export function useShowMore<T>(items: T[], first: number) {
  const [all, setAll] = useState(false)
  const listRef = useRef<HTMLElement | null>(null)
  const hidden = all ? 0 : Math.max(0, items.length - first)
  function show() {
    setAll(true)
    requestAnimationFrame(() => listRef.current?.children[first]?.querySelector<HTMLElement>('a, button, summary')?.focus())
  }
  const more =
    hidden > 0 ? (
      <Button onClick={show} className="max-sm:w-full">
        Show {hidden} more
      </Button>
    ) : null
  return {
    shown: hidden > 0 ? items.slice(0, first) : items,
    more,
    list: (x: HTMLElement | null) => void (listRef.current = x),
  }
}

// ---- long lists fold (G-14) ----

/** Groups under a heading each, folded with the browser's own <details>; `open` names the groups shown open. `note` (the server's words) replaces the item count. */
export function Folds<T>({
  groups,
  open,
  children,
}: {
  groups: { title: string; items: T[]; note?: string }[]
  open: (index: number) => boolean
  children: (items: T[]) => ReactNode
}) {
  return (
    <div className="space-y-3">
      {groups.map((group, i) => (
        <details key={group.title} open={open(i)} className="group rounded-xl border border-line bg-surface">
          <summary className="flex min-h-12 items-center justify-between gap-3 rounded-xl px-4 py-2 font-medium sm:px-5 [&::-webkit-details-marker]:hidden">
            <span>
              {group.title} <span className="font-normal text-muted">· {group.note ?? group.items.length}</span>
            </span>
            <Icon name="down" className="size-4.5 text-muted transition-transform duration-150 group-open:rotate-180" />
          </summary>
          <div className="border-t border-line">{children(group.items)}</div>
        </details>
      ))}
    </div>
  )
}

// ---- the pay bar (v5): the total, the deadline once and the one button ----

/**
 * On a phone fixed above the bottom menu. On a desk it ends the list but sticks to the bottom of the window while the list is longer
 * than the window, so the total, the deadline and the button are in view without scrolling (DESIGN 4).
 */
export function PayBar({ total, deadline, children }: { total: ReactNode; deadline: ReactNode; children: ReactNode }) {
  return (
    <div
      className="max-lg:fixed max-lg:inset-x-0 max-lg:bottom-[calc(4.25rem+env(safe-area-inset-bottom))] max-lg:z-20 max-lg:px-3 max-lg:pb-2 lg:sticky lg:bottom-4 lg:z-10"
    >
      <div className="mx-auto flex max-w-2xl flex-wrap items-center justify-between gap-x-4 gap-y-2 rounded-xl border border-line bg-float p-3 shadow-float sm:p-4">
        <div className="min-w-0">
          <p className="text-[1.75rem] leading-none font-semibold tabular-nums">{total}</p>
          <p className="mt-1 text-sm text-muted">{deadline}</p>
        </div>
        <div className="flex gap-2 max-sm:w-full max-sm:*:flex-1">{children}</div>
      </div>
    </div>
  )
}
