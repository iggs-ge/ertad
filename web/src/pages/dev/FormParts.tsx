import { useState } from 'react'
import type { HowOften } from '../../api/types'
import { Combobox } from '../../components/Combobox'
import { AmountField, Checkbox, ChoiceCards, MoneyField, NumberField, Segmented, SelectField, SuggestPrice, Switch, TextArea, TextField } from '../../components/forms'
import { Actions, Button, Section } from '../../components/ui'
import { unitName } from '../../lib/format'
import { howOftenName } from '../../lib/labels'
import { groups } from './data'

export function JoinForm({ onClose }: { onClose: () => void }) {
  const [amount, setAmount] = useState<number | null>(10)
  const [highest, setHighest] = useState<number | null>(null)
  const [automatic, setAutomatic] = useState(false)
  return (
    <form
      onSubmit={(e) => {
        e.preventDefault()
        onClose()
      }}
    >
      <div className="space-y-5">
        <AmountField label="Amount" value={amount} onChange={setAmount} unit="kg" smallest={1} most={50} />
        <MoneyField
          label="Highest price, if you have one"
          unit="kg"
          value={highest}
          onChange={setHighest}
          hint={<SuggestPrice price={1.8} text="The normal shop price is" onUse={setHighest} />}
        />
        <Checkbox
          checked={automatic}
          disabled={highest === null}
          onChange={setAutomatic}
          hint="We say yes for you at this price or less. You can still change it for a day."
        >
          Buy automatically
        </Checkbox>
        <p className="text-muted">Joining does not bind you. We ask you when the final price is there.</p>
      </div>
      <Actions>
        <Button kind="primary" type="submit">
          Join for {amount ?? '…'} kg
        </Button>
        <Button onClick={onClose}>Back</Button>
      </Actions>
    </form>
  )
}

export function FormParts() {
  const [name, setName] = useState('')
  const [often, setOften] = useState<HowOften>('once')
  const [buy, setBuy] = useState<'automatic' | 'askMe' | null>(null)
  const [amount, setAmount] = useState<number | null>(0.5)
  const [people, setPeople] = useState<number | null>(4)
  const [on, setOn] = useState(true)
  const [area, setArea] = useState('1')
  const [search, setSearch] = useState('')
  const [list, setList] = useState('')
  const found = search ? groups.filter((x) => x.product.name.toLowerCase().includes(search.toLowerCase())) : []
  return (
    <Section title="Forms" hint="Leave a field empty and tap “Save” to see how a mistake is shown.">
      <form className="grid gap-x-10 gap-y-5 lg:grid-cols-2" onSubmit={(e) => e.preventDefault()}>
        <div className="space-y-5">
          <Combobox
            label="What do you need?"
            value={search}
            onChange={setSearch}
            placeholder="Potatoes, milk, nappies…"
            empty="Nothing found. You can keep it as you wrote it."
            options={found.map((x) => ({ key: x.code, text: x.product.name, note: `per ${unitName(1, x.product.unit)}`, onPick: () => setSearch(x.product.name) }))}
          />
          <TextField label="Name" value={name} onChange={setName} required autoComplete="name" />
          <TextField label="Email" type="email" value="nino@example.com" onChange={() => {}} error="This email is in use. Sign in instead." />
          <AmountField label="Honey" value={amount} onChange={setAmount} unit="kg" smallest={0.1} most={3} hint="In steps of 0.1 kg." />
          <NumberField label="People in your home" value={people} onChange={setPeople} min={1} max={8} decimals={0} required />
          <SelectField
            label="Area"
            value={area}
            onChange={setArea}
            options={[
              { value: '1', label: 'Green Hill' },
              { value: '2', label: 'River Side' },
            ]}
          />
        </div>
        <div className="space-y-5">
          <Segmented
            showLabel
            label="How often"
            value={often}
            onChange={setOften}
            options={(Object.keys(howOftenName) as HowOften[]).map((value) => ({ value, label: howOftenName[value] }))}
          />
          <ChoiceCards
            label="When the price is there"
            required
            value={buy}
            onChange={setBuy}
            options={[
              { value: 'automatic', label: 'Buy automatically at or below my highest price', text: 'You set a highest price for each product.' },
              {
                value: 'askMe',
                label: 'Ask me each time',
                text: 'For each delivery you have a day to say yes, normally from 20:00 six days before it. Without your answer we buy nothing. We ask here in the app, not by email or SMS.',
              },
            ]}
          />
          <TextArea label="Your list" value={list} onChange={setList} rows={3} placeholder={'milk 4 l weekly\n2 kg rice'} />
          <Switch checked={on} onChange={setOn}>
            Show only groups with a price
          </Switch>
        </div>
        <Button kind="primary" type="submit" className="lg:justify-self-start">
          Save
        </Button>
      </form>
    </Section>
  )
}
