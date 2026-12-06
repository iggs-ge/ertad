import { useState } from 'react'
import { Baskets } from '../../components/admin/Baskets'
import { CategoryRates } from '../../components/admin/CategoryRates'
import { ProductDialog } from '../../components/admin/ProductForm'
import { Products } from '../../components/admin/Products'
import { Segmented } from '../../components/forms'
import { useToast } from '../../components/toast'
import { Button, Page } from '../../components/ui'
import { useFilter } from '../../components/work'

/** /admin/catalogue: PRODUCT.md A-4. Products with Georgian words and shop prices, categories with their commission, baskets. */
export default function CataloguePage() {
  const filter = useFilter()
  const view = filter.get('view') || 'products'
  const [adding, setAdding] = useState(false)
  const toast = useToast()
  return (
    <Page
      title="Catalogue"
      actions={
        view === 'products' && (
          <Button kind="primary" icon="plus" onClick={() => setAdding(true)}>
            New product
          </Button>
        )
      }
    >
      <div className="space-y-6">
        <Segmented
          label="Part of the catalogue"
          value={view}
          onChange={(x) => filter.set('view', x === 'products' ? '' : x)}
          options={[
            { value: 'products', label: 'Products' },
            { value: 'categories', label: 'Categories' },
            { value: 'baskets', label: 'Baskets' },
          ]}
        />
        {view === 'baskets' ? <Baskets /> : view === 'categories' ? <CategoryRates commissionOn={null} /> : <Products />}
      </div>
      {adding && (
        <ProductDialog
          product={null}
          onClose={() => setAdding(false)}
          onSaved={(x) => {
            toast({ text: `${x.name} added` })
            setAdding(false)
          }}
        />
      )}
    </Page>
  )
}
