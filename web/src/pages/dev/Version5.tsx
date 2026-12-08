import { useState } from 'react'
import { PriceBars } from '../../components/charts'
import { DRAWINGS, DrawingTile } from '../../components/drawings'
import { AddressFields, noAddress } from '../../components/forms'
import { FarWindow, Windows } from '../../components/group'
import { Button, CodeChip, Folds, PayBar, SeasonChip, Section, WindowChip } from '../../components/ui'
import { groups } from './data'

/** The parts that came with version 5 (DESIGN.md v5): drawings, chips, windows, the pay bar, folds, address fields and price bars. Made up. */
export function Version5Parts() {
  const [address, setAddress] = useState(noAddress)
  const product = groups[0].product
  return (
    <>
      <Section title="Drawings" hint="One per kind of thing; an unknown key gets its first letter.">
        <ul className="grid grid-cols-4 gap-3 sm:grid-cols-8">
          {[...DRAWINGS, 'letter' as const].map((x) => (
            <li key={x} className="flex flex-col items-center gap-1 text-sm text-muted">
              <DrawingTile drawing={x} name={x === 'letter' ? 'Zebra cake' : x} className="size-14" />
              {x}
            </li>
          ))}
        </ul>
      </Section>
      <Section title="Chips">
        <div className="flex flex-wrap items-center gap-3">
          <SeasonChip>New Year feast</SeasonChip>
          <SeasonChip>Firewood: opens on 1 Sep</SeasonChip>
          <WindowChip>Sat 26 Dec, 10:00–14:00</WindowChip>
          <CodeChip code="615 204" label="Captain code" />
        </div>
      </Section>
      <Section title="Windows">
        <div className="space-y-3">
          <div className="overflow-hidden rounded-xl border border-line">
            <Windows households={13} mine />
          </div>
          <div className="overflow-hidden rounded-xl border border-line">
            <Windows households={null} />
          </div>
          <div className="overflow-hidden rounded-xl border border-line">
            <Windows households={5} noun="flat" />
          </div>
          <div className="overflow-hidden rounded-xl border border-line">
            <FarWindow name="Lomidze family" area="Green Hill" />
          </div>
        </div>
      </Section>
      <Section title="Folds">
        <Folds groups={[{ title: 'December 2026', items: ['Potatoes, 10 kg', 'Milk, 4 l'] }, { title: 'November 2026', items: ['Honey, 1 kg'] }]} open={(i) => i === 0}>
          {(items) => (
            <ul className="space-y-1 px-4 py-3">
              {items.map((x) => (
                <li key={x}>{x}</li>
              ))}
            </ul>
          )}
        </Folds>
      </Section>
      <Section title="Address">
        <div className="max-w-md">
          <AddressFields value={address} onChange={setAddress} required flatNeeded={false} hint="Only the supplier of your order sees it." />
        </div>
      </Section>
      <Section title="Price bars">
        <PriceBars
          rows={[
            { product, paid: 1.31, shopPrice: { price: 1.8 }, percentLess: 27, households: 14 },
            { product: { ...product, id: 99, name: 'Honey' }, paid: 21.5, shopPrice: { price: 24 }, percentLess: 10, households: 6 },
          ]}
        />
      </Section>
      <Section title="Pay bar" hint="Fixed above the bottom menu on a phone; at the end of the list on a desk.">
        <div className="relative *:max-lg:static">
          <PayBar total="24.58 ₾" deadline="2 prices, pay by today, 20:00. No answer means no.">
            <Button kind="primary" className="min-h-12 px-6">
              Pay for all
            </Button>
          </PayBar>
        </div>
      </Section>
    </>
  )
}
