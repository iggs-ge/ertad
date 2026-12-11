import { useState, type FormEvent } from 'react'
import { useAreaRows, useSaveArea } from '../../api/admin'
import type { AreaRow } from '../../api/types'
import { fieldError, TextField } from '../../components/forms'
import { useToast } from '../../components/toast'
import { Actions, Button, cellClass, Dialog, EmptyState, linkClass, Loaded, numberCellClass, Page, Table } from '../../components/ui'
import { day, dayWithYear } from '../../lib/format'

/** /admin/areas: PRODUCT.md A-5. An area is a name and a weekday, given by its first delivery day. */
export default function AreasPage() {
  const query = useAreaRows()
  const [open, setOpen] = useState<AreaRow | 'new' | null>(null)
  return (
    <Page
      title="Areas"
      actions={
        <Button kind="primary" icon="plus" onClick={() => setOpen('new')}>
          New area
        </Button>
      }
    >
      <Loaded query={query}>
        {(areas) =>
          areas.length > 0 ? (
            <Table label="Areas" head={[{ text: 'Area' }, { text: 'Delivery day' }, { text: 'Households', right: true }, { text: 'Suppliers', right: true }]}>
              {areas.map((x) => (
                <tr key={x.id}>
                  <th scope="row" className={`min-w-40 font-normal ${cellClass}`}>
                    <button type="button" className={`inline-flex min-h-11 items-center text-left text-[15px] font-medium ${linkClass}`} onClick={() => setOpen(x)}>
                      {x.name}
                    </button>
                  </th>
                  <td className={`min-w-48 ${cellClass}`}>
                    Every {day(x.firstDeliveryDay).slice(0, 3)}, from {dayWithYear(x.firstDeliveryDay)}
                  </td>
                  <td className={numberCellClass}>{x.households}</td>
                  <td className={numberCellClass}>{x.suppliers}</td>
                </tr>
              ))}
            </Table>
          ) : (
            <EmptyState title="No areas yet" action={<Button onClick={() => setOpen('new')}>Add the first one</Button>}>
              Households choose their area when they sign up; suppliers choose the areas they serve.
            </EmptyState>
          )
        }
      </Loaded>
      {open && <AreaDialog area={open === 'new' ? null : open} onClose={() => setOpen(null)} />}
    </Page>
  )
}

function AreaDialog({ area, onClose }: { area: AreaRow | null; onClose: () => void }) {
  const save = useSaveArea()
  const toast = useToast()
  const [name, setName] = useState(area?.name ?? '')
  const [first, setFirst] = useState(area?.firstDeliveryDay ?? '')
  function submit(e: FormEvent) {
    e.preventDefault()
    save.mutate(
      { id: area?.id ?? null, name: name.trim(), firstDeliveryDay: first },
      {
        onSuccess: (x) => {
          toast({ text: `${x.name} saved` })
          onClose()
        },
      },
    )
  }
  return (
    <Dialog title={area ? area.name : 'New area'} onClose={onClose}>
      <form onSubmit={submit} className="space-y-4">
        <TextField label="Name" required maxLength={80} value={name} onChange={setName} error={fieldError(save.error, 'name')} />
        <TextField
          label="First delivery day"
          type="date"
          required
          disabled={area?.firstDayFixed}
          value={first}
          onChange={setFirst}
          hint={area?.firstDayFixed ? 'Fixed: the area has groups already.' : 'Its weekday is the delivery day, every 7 days from it.'}
          error={fieldError(save.error, 'firstDeliveryDay')}
        />
        <Actions error={save.error}>
          <Button type="submit" kind="primary" busy={save.isPending}>
            Save the area
          </Button>
          <Button onClick={onClose}>Back</Button>
        </Actions>
      </form>
    </Dialog>
  )
}
