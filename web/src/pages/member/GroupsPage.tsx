import { useState } from 'react'
import { useSearchParams } from 'react-router'
import { useGroups } from '../../api/member'
import type { Category } from '../../api/types'
import { SelectField, TextField } from '../../components/forms'
import { GroupCards } from '../../components/member/GroupCards'
import { useDebounced } from '../../components/member/useDebounced'
import { Button, ButtonLink, EmptyState, Loaded, Page } from '../../components/ui'
import { useMyHousehold } from '../../layouts/AppShell'
import { CATEGORIES, categoryName } from '../../lib/labels'

const sorts = ['closing', 'saving', 'households'] as const

/** /groups: PRODUCT.md M-4 */
export default function GroupsPage() {
  const household = useMyHousehold()
  const [params, setParams] = useSearchParams()
  const category = CATEGORIES.find((x) => x === params.get('category'))
  const sort = sorts.find((x) => x === params.get('sort')) ?? 'closing'
  const [text, setText] = useState('')
  const q = useDebounced(text.trim())
  const groups = useGroups({ category, sort, q })

  // In the address, so "back" from a group shows the same list.
  function set(name: string, value: string) {
    setParams(
      (now) => {
        if (value) now.set(name, value)
        else now.delete(name)
        return now
      },
      { replace: true },
    )
  }

  return (
    <Page title="Groups" lead={`Open and in their live auction in ${household.areaName}.${household.kind === 'business' ? '' : ' Joining does not bind you.'}`}>
      <div className="space-y-5">
        <div className="grid grid-cols-2 items-end gap-3 sm:gap-x-4 lg:grid-cols-3">
          <div className="col-span-2 lg:col-span-1">
            <TextField label="Search" type="search" value={text} onChange={setText} placeholder="Potatoes, milk…" />
          </div>
          <SelectField<Category | ''>
            label="Category"
            value={category ?? ''}
            onChange={(x) => set('category', x)}
            options={[{ value: '', label: 'All categories' }, ...CATEGORIES.map((x) => ({ value: x, label: categoryName[x] }))]}
          />
          <SelectField
            label="Sort by"
            value={sort}
            onChange={(x) => set('sort', x === 'closing' ? '' : x)}
            options={[
              { value: 'closing', label: 'Closes first' },
              { value: 'saving', label: 'Saves most' },
              { value: 'households', label: 'Most households' },
            ]}
          />
        </div>
        <Loaded query={groups}>
          {(data) =>
            data.length > 0 ? (
              <section aria-labelledby="open-groups">
                <h2 id="open-groups" className="sr-only">
                  Open groups in {household.areaName}
                </h2>
                <GroupCards groups={data} first={8} />
              </section>
            ) : q || category ? (
              <EmptyState
                title="No open group fits"
                action={
                  <>
                    <ButtonLink kind="primary" to={q ? `/want?${new URLSearchParams({ text: q })}` : '/want'}>
                      Say what you want
                    </ButtonLink>
                    <Button
                      onClick={() => {
                        setText('')
                        set('category', '')
                      }}
                    >
                      Show all groups
                    </Button>
                  </>
                }
              >
                Say what you want, and we start a group for it.
              </EmptyState>
            ) : (
              <EmptyState
                title={`No group is open in ${household.areaName}`}
                action={
                  <ButtonLink kind="primary" to="/want">
                    Say what you want
                  </ButtonLink>
                }
              >
                A group starts when a household wants something. Yours can be the first.
              </EmptyState>
            )
          }
        </Loaded>
      </div>
    </Page>
  )
}
