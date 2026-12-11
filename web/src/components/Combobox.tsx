import { useId, useState, type KeyboardEvent, type ReactNode } from 'react'
import { useProductSearch, useSession } from '../api/account'
import type { ProductHit } from '../api/types'
import { money, opensDay, unitName } from '../lib/format'
import { ProductTile } from './drawings'
import { FieldShell, inputClass, type FieldProps } from './forms'

export interface ComboOption {
  key: string | number
  text: ReactNode
  /** Small, at the right. */
  note?: ReactNode
  onPick: () => void
}

/**
 * A text field with a list of suggestions (ARIA: combobox with a list). Nothing is chosen at the start, so Enter means what was typed:
 * `onEnter` decides what that is.
 */
export function Combobox({
  value,
  onChange,
  options,
  onEnter,
  empty,
  placeholder,
  ...field
}: FieldProps & {
  value: string
  onChange: (text: string) => void
  options: ComboOption[]
  onEnter?: () => void
  /** Shown instead of the list when something is typed and nothing fits. */
  empty?: string
  placeholder?: string
}) {
  const id = useId()
  const [open, setOpen] = useState(false)
  const [active, setActive] = useState(-1)
  const expanded = open && options.length > 0
  // The list can get shorter while the answer comes in.
  const at = active < options.length ? active : -1

  function close() {
    setOpen(false)
    setActive(-1)
  }

  function pick(option: ComboOption) {
    option.onPick()
    close()
  }

  function keyDown(e: KeyboardEvent<HTMLInputElement>) {
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
      e.preventDefault()
      setOpen(true)
      if (options.length > 0) setActive(e.key === 'ArrowDown' ? (at + 1) % options.length : (at <= 0 ? options.length : at) - 1)
    } else if (e.key === 'Enter' && !e.nativeEvent.isComposing) {
      if (!(expanded && at >= 0) && !onEnter) return
      e.preventDefault()
      if (expanded && at >= 0) pick(options[at])
      else onEnter?.()
      close()
    } else if (e.key === 'Escape' && expanded) {
      // Only the list closes: not the dialog around it, and the text stays.
      e.preventDefault()
      e.stopPropagation()
      close()
    }
  }

  return (
    <FieldShell id={id} {...field}>
      {(describedBy) => (
        <div className="relative">
          <input
            id={id}
            type="text"
            role="combobox"
            aria-expanded={expanded}
            aria-controls={`${id}-list`}
            aria-autocomplete="list"
            aria-activedescendant={expanded && at >= 0 ? `${id}-${at}` : undefined}
            aria-invalid={Boolean(field.error) || undefined}
            aria-describedby={describedBy}
            autoComplete="off"
            placeholder={placeholder}
            value={value}
            onChange={(e) => {
              onChange(e.target.value)
              setActive(-1)
              setOpen(true)
            }}
            onClick={() => setOpen(true)}
            onBlur={close}
            onKeyDown={keyDown}
            className={inputClass}
          />
          <span aria-live="polite" className="sr-only">
            {expanded && `${options.length} suggestions`}
          </span>
          {open && value.trim() !== '' && options.length === 0 && empty && <p className="mt-1 text-sm text-muted">{empty}</p>}
          {expanded && (
            <div
              id={`${id}-list`}
              role="listbox"
              aria-label={field.label}
              className="absolute inset-x-0 z-20 mt-1 max-h-72 overflow-y-auto overscroll-contain rounded-xl border border-line bg-float p-1 shadow-float"
            >
              {options.map((option, i) => (
                // The keys are in the field, which points here with aria-activedescendant.
                // eslint-disable-next-line jsx-a11y/click-events-have-key-events
                <div
                  key={option.key}
                  id={`${id}-${i}`}
                  role="option"
                  tabIndex={-1}
                  aria-selected={i === at}
                  ref={(node) => {
                    if (i === at) node?.scrollIntoView({ block: 'nearest' })
                  }}
                  onMouseDown={(e) => e.preventDefault()}
                  onClick={() => pick(option)}
                  className={`flex min-h-11 cursor-pointer items-center justify-between gap-4 rounded-lg px-2.5 py-1.5 ${i === at ? 'bg-accent-soft' : 'hover:bg-well'}`}
                >
                  <span className="min-w-0 wrap-anywhere">{option.text}</span>
                  {option.note && <span className="shrink-0 text-right text-sm text-muted tabular-nums">{option.note}</span>}
                </div>
              ))}
            </div>
          )}
        </div>
      )}
    </FieldShell>
  )
}

/** Search in the catalogue: member "I want", operator matching and baskets. Clears itself after a choice. */
export function ProductPicker({ onPick, placeholder = 'Potatoes, milk, nappies…', ...field }: FieldProps & { onPick: (hit: ProductHit) => void; placeholder?: string }) {
  const [text, setText] = useState('')
  const hits = useProductSearch({ q: text, limit: 8 })
  const today = useSession().data?.today
  return (
    <Combobox
      {...field}
      value={text}
      onChange={setText}
      placeholder={placeholder}
      empty={hits.isSuccess ? `Nothing in the catalogue for “${text.trim()}”.` : undefined}
      options={(text.trim() ? (hits.data ?? []) : []).map((hit) => ({
        key: hit.product.id,
        text: (
          <span className="flex items-center gap-3">
            <ProductTile product={hit.product} className="size-9" />
            {/* M-3, v5: a guess must be chosen by the person; nothing is bought on a guess. */}
            <span>
              {hit.guess ? `Did you mean ${hit.product.name}?` : hit.product.name}
              {hit.product.season && !hit.product.season.open && hit.product.season.opensOn && (
                <span className="block text-sm text-season">Opens on {opensDay(hit.product.season.opensOn, today)}</span>
              )}
            </span>
          </span>
        ),
        note: hit.shopPrice ? (
          <>
            Shop {money(hit.shopPrice.price)}
            <br />
            per {unitName(1, hit.product.unit)}
          </>
        ) : (
          `per ${unitName(1, hit.product.unit)}`
        ),
        onPick: () => {
          setText('')
          onPick(hit)
        },
      }))}
    />
  )
}
