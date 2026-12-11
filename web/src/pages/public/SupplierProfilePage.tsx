import { useParams } from 'react-router'
import { useSupplierProfile } from '../../api/account'
import { Card, EmptyState, Facts, Loaded, Page, Section } from '../../components/ui'
import { count, rate } from '../../components/work'
import { day, number } from '../../lib/format'
import { useCategoryInfo } from '../../components/supplier/categories'
import { wayName } from '../../lib/labels'

/** /suppliers/:id: PRODUCT.md S-7, what anyone may know about a supplier. Never a household's name. */
export default function SupplierProfilePage() {
  const query = useSupplierProfile(Number(useParams().id))
  const { name } = useCategoryInfo()
  return (
    <Loaded query={query}>
      {(x) => (
        <Page title={x.name} lead={x.isNew ? 'New on Ertad: fewer than 3 orders delivered.' : undefined}>
          <div className="space-y-8 lg:space-y-10">
            <Facts
              items={[
                { label: 'Sells', value: x.categories.map(name).join(', ') },
                { label: 'Areas', value: x.areas.join(', ') },
                { label: 'Delivers', value: x.ways.map((w, i) => (i ? wayName[w].toLowerCase() : wayName[w])).join(' and ') },
                { label: 'Delivered', value: count(x.delivered, 'order') },
                { label: 'On time', value: x.onTimePercent === null ? 'Not yet known' : rate(x.onTimePercent) },
                { label: 'Rating', value: x.rating === null ? 'No ratings yet' : `${number(x.rating, 1)} of 5, from ${count(x.ratings, 'rating')}` },
              ]}
            />
            <Section title="What households wrote" hint="The last 20 ratings with a text. Who wrote them is never shown.">
              {x.texts.length > 0 ? (
                <ul className="grid gap-3 lg:grid-cols-2">
                  {x.texts.map((t, i) => (
                    <li key={i}>
                      <Card>
                        <p className="font-semibold">{t.stars} of 5</p>
                        <p className="mt-1 wrap-anywhere">“{t.text}”</p>
                        <p className="mt-1 text-sm text-muted">{day(t.day)}</p>
                      </Card>
                    </li>
                  ))}
                </ul>
              ) : (
                <EmptyState title="No texts yet" />
              )}
            </Section>
          </div>
        </Page>
      )}
    </Loaded>
  )
}
