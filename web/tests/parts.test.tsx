import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { expect, test, vi } from 'vitest'
import { AmountField, ChoiceCards, MoneyField } from '../src/components/forms'
import { Windows } from '../src/components/group'
import { periodText } from '../src/components/work'

test('no window without a household', () => {
  const { container } = render(<Windows households={0}>Be the first</Windows>)
  expect(container.querySelector('.bg-lamp')).toBeNull()
})

function Honey() {
  const [value, setValue] = useState<number | null>(0.2)
  return <AmountField label="Honey" value={value} onChange={setValue} unit="kg" smallest={0.1} most={0.3} />
}

test('the amount moves in the steps of the product and stops at its limits', async () => {
  const user = userEvent.setup()
  render(<Honey />)
  const field = screen.getByLabelText<HTMLInputElement>('Honey')
  await user.click(screen.getByRole('button', { name: 'More: Honey' }))
  expect(field.value).toBe('0.3')
  await user.click(screen.getByRole('button', { name: 'More: Honey' }))
  expect(field.value).toBe('0.3')
  await user.clear(field)
  await user.type(field, '0.25')
  expect(field.validity.valid).toBe(false)
})

function Highest({ onChange }: { onChange: (value: number | null) => void }) {
  const [value, setValue] = useState<number | null>(1.3)
  return (
    <MoneyField
      label="Highest price"
      unit="kg"
      value={value}
      onChange={(x) => {
        setValue(x)
        onChange(x)
      }}
    />
  )
}

test('money is shown with two decimals and read with a comma', async () => {
  const user = userEvent.setup()
  const onChange = vi.fn()
  render(<Highest onChange={onChange} />)
  const field = screen.getByLabelText<HTMLInputElement>('Highest price')
  expect(field.value).toBe('1.30')
  await user.clear(field)
  await user.type(field, '1,8')
  expect(onChange).toHaveBeenLastCalledWith(1.8)
})

test('nothing is chosen before the person has chosen', async () => {
  const user = userEvent.setup()
  const onChange = vi.fn()
  render(
    <ChoiceCards
      label="When the price is there"
      required
      value={null}
      onChange={onChange}
      options={[
        { value: 'automatic', label: 'Buy automatically' },
        { value: 'askMe', label: 'Ask me' },
      ]}
    />,
  )
  expect(screen.getAllByRole<HTMLInputElement>('radio').some((x) => x.checked)).toBe(false)
  await user.click(screen.getByRole('radio', { name: 'Ask me' }))
  expect(onChange).toHaveBeenCalledWith('askMe')
})

test('the chosen days are written as Ertad writes dates, day first', () => {
  expect(periodText('2026-12-01', '2026-12-31')).toBe('Tue 1 Dec to Thu 31 Dec 2026')
  expect(periodText('2026-12-01', '2027-01-31')).toBe('Tue 1 Dec 2026 to Sun 31 Jan 2027')
})
