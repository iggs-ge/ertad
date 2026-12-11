import { QRCodeSVG } from 'qrcode.react'
import { useEffect, useId, useState } from 'react'
import { Button } from './ui'
import { inputClass } from './forms'

/** Always dark on white, also in dark mode: many phones do not read it the other way round. */
export function QrCode({ value, label, className = 'size-40' }: { value: string; label: string; className?: string }) {
  return (
    <span role="img" aria-label={label} className={`block rounded-lg bg-white p-2.5 ${className}`}>
      <QRCodeSVG value={value} marginSize={0} className="size-full" fgColor="#2b1729" bgColor="#ffffff" />
    </span>
  )
}

/** A link or a text to pass on, with a copy button. */
export function CopyField({ label, value }: { label: string; value: string }) {
  const id = useId()
  const [copied, setCopied] = useState(false)
  useEffect(() => {
    if (!copied) return
    const timer = setTimeout(() => setCopied(false), 3000)
    return () => clearTimeout(timer)
  }, [copied])
  return (
    <div>
      <label htmlFor={id} className="mb-1 block text-[15px] font-medium">
        {label}
      </label>
      <div className="flex gap-2">
        <input id={id} readOnly value={value} onFocus={(e) => e.target.select()} className={`min-w-0 ${inputClass}`} />
        {/* 5.2 walk: at 390 px the long link squeezed the button to "Co" over "py"; the field gives way, never the word. */}
        <Button className="shrink-0 whitespace-nowrap" icon={copied ? 'check' : 'copy'} onClick={() => void navigator.clipboard.writeText(value).then(() => setCopied(true))}>
          <span aria-live="polite">{copied ? 'Copied' : 'Copy'}</span>
        </Button>
      </div>
    </div>
  )
}

/**
 * The delivery code of an order: the household shows it or reads it out at handover. The QR opens the handover page of the supplier (TECHNICAL.md 2).
 * `captainLabel`: a captain-way order (M-13.3). The captain types the neighbour's code, so there is no QR; the label is the server's ("Give Eka (flat 3) this code").
 */
/** `visit`: a service (S-9.3): the worker asks for the code on arrival, before starting. */
export function CollectCode({ code, captainLabel, visit = false }: { code: string; captainLabel?: string; visit?: boolean }) {
  return (
    <div className="flex flex-wrap items-center gap-x-6 gap-y-4 rounded-xl bg-wall p-5 text-on-wall">
      {!captainLabel && <QrCode value={`${window.location.origin}/supplier/handover?code=${code}`} label={`QR code for ${code}`} className="size-32" />}
      <div>
        <p className="text-on-wall-soft">{captainLabel ? 'Your code for the captain' : visit ? 'Your visit code' : 'Your delivery code'}</p>
        <p className="text-[2.5rem] leading-tight font-semibold tracking-wide tabular-nums">
          {code.length === 6 ? `${code.slice(0, 3)} ${code.slice(3)}` : code}
        </p>
        <p className="text-on-wall-soft">{captainLabel ?? (visit ? 'Give it to the worker before the work starts.' : 'Give it to the supplier at handover.')}</p>
      </div>
    </div>
  )
}
