import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from 'react'
import { Icon } from './icons'

interface Toast {
  text: string
  /** Undo, where the server can undo. */
  action?: { label: string; run: () => void }
}

const Context = createContext<(toast: Toast) => void>(() => {})

/** A short confirmation at the bottom. Only for what the page itself does not show; deadlines and amounts belong on the page. */
export const useToast = () => useContext(Context)

export function ToastProvider({ children }: { children: ReactNode }) {
  const [toast, setToast] = useState<Toast | null>(null)
  const show = useCallback((next: Toast) => setToast(next), [])

  useEffect(() => {
    if (!toast) return
    const timer = setTimeout(() => setToast(null), toast.action ? 10_000 : 5000)
    return () => clearTimeout(timer)
  }, [toast])

  return (
    <Context value={show}>
      {children}
      <div role="status" className="pointer-events-none fixed inset-x-4 bottom-24 z-50 flex justify-center lg:bottom-8">
        {toast && (
          <div className="pointer-events-auto flex animate-rise items-center gap-3 rounded-xl bg-ink px-4 py-3 text-canvas shadow-float">
            <Icon name="check" />
            <span className="min-w-0">{toast.text}</span>
            {toast.action && (
              <button
                type="button"
                className="min-h-11 shrink-0 font-semibold underline underline-offset-4 focus-visible:outline-canvas"
                onClick={() => {
                  toast.action?.run()
                  setToast(null)
                }}
              >
                {toast.action.label}
              </button>
            )}
          </div>
        )}
      </div>
    </Context>
  )
}
