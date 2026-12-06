import { Icon } from './icons'

/** Yes and No have the same size and weight (M-6.2). Nothing is chosen before the person, or the rule it set in advance, has chosen. */
export function YesNo({
  label,
  value,
  onAnswer,
  disabled = false,
  yes = 'Yes, buy it',
  no = 'No',
}: {
  label: string
  value: 'yes' | 'no' | null
  onAnswer: (answer: 'yes' | 'no') => void
  disabled?: boolean
  yes?: string
  no?: string
}) {
  return (
    <div role="group" aria-label={label} className="grid grid-cols-2 gap-2">
      {(['yes', 'no'] as const).map((answer) => (
        <button
          key={answer}
          type="button"
          disabled={disabled}
          aria-pressed={value === answer}
          onClick={() => onAnswer(answer)}
          className="inline-flex min-h-12 items-center justify-center gap-2 rounded-lg border border-edge px-3 text-center leading-tight font-medium transition-colors duration-150 enabled:hover:bg-well disabled:opacity-50 aria-pressed:border-accent aria-pressed:bg-accent aria-pressed:text-on-accent"
        >
          {value === answer && <Icon name="check" />}
          {answer === 'yes' ? yes : no}
        </button>
      ))}
    </div>
  )
}
