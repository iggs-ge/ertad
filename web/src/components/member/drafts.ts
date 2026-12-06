import type { Amount, ExistingWish, HowOften, ListRow, Money, PossibleDay, Product, ProductHit, Rhythm, ShopPrice, WishInput } from '../../api/types'

/** One thing on the check page, before anything is saved. */
export interface Draft {
  key: number
  written: string
  product: Product | null
  /** "Keep as I wrote it": a wish in words. */
  asWritten: boolean
  freeText: string
  freeAmount: string
  near: ListRow['near']
  amount: Amount | null
  howOften: HowOften
  maxPrice: Money | null
  autoBuy: boolean
  neededBy: string
  notes: string[]
  shopPrice: ShopPrice | null
  existing: ExistingWish | null
  possible: PossibleDay | null
  open: boolean
}

let lastKey = 0

const empty = {
  written: '',
  asWritten: false,
  freeText: '',
  freeAmount: '',
  near: [],
  howOften: 'once',
  maxPrice: null,
  autoBuy: false,
  neededBy: '',
  notes: [],
  existing: null,
  possible: null,
} as const

export const boughtOnce = 'Bought once, because home and electronics cannot repeat.'

/** M-3.6. With a note, because the person wrote it differently. */
export const possibleRhythm = (product: Product | null, howOften: HowOften, notes: string[]) =>
  product?.category === 'homeElectronics' && howOften !== 'once' ? { howOften: 'once' as const, notes: [...notes, boughtOnce] } : { howOften, notes }

export const draftOfRow = (row: ListRow): Draft => ({
  ...empty,
  ...row,
  ...possibleRhythm(row.product, row.howOften, row.notes),
  key: ++lastKey,
  freeAmount: row.freeAmount ?? '',
  open: false,
})

export const draftOfProduct = ({ product, shopPrice, lastAmount }: ProductHit, values: Partial<Draft> = {}): Draft => ({
  ...empty,
  near: [],
  notes: [],
  key: ++lastKey,
  product,
  shopPrice,
  amount: lastAmount ?? product.smallest,
  open: true,
  ...values,
})

/** What the household already has, when it stands in the way of this draft. A one-time wish and a subscription can exist side by side. */
export function conflictOf({ product, existing, howOften }: Draft): ExistingWish | null {
  if (!existing || existing.productId !== product?.id) return null
  return (howOften === 'once') === (existing.wishId !== null) ? existing : null
}

export const isReady = (x: Draft) => conflictOf(x) === null && (x.product ? x.amount !== null : x.asWritten && x.freeText.trim() !== '')

export const inputOf = (x: Draft): WishInput =>
  x.product
    ? {
        productId: x.product.id,
        freeText: null,
        freeAmount: null,
        amount: x.amount,
        howOften: x.howOften,
        maxPrice: x.maxPrice,
        autoBuy: x.autoBuy,
        neededBy: x.howOften === 'once' ? x.neededBy || null : null,
      }
    : { productId: null, freeText: x.freeText.trim(), freeAmount: x.freeAmount.trim() || null, amount: null, howOften: 'once', maxPrice: null, autoBuy: false, neededBy: null }

/** M-3.6 */
export const ownListName: Record<Rhythm, string> = { weekly: 'My weekly list', every2Weeks: 'My 2-week list', every4Weeks: 'My 4-week list' }
