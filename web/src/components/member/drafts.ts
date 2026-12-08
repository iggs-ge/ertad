import type { Amount, AutoOffer, ExistingWish, HowOften, LimitFrom, ListRow, Money, PossibleDay, Product, ProductHit, Rhythm, ShopPrice, WishInput } from '../../api/types'
import type { DeliveryDraft } from './autoBuy'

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
  limitFrom: LimitFrom
  /** M-3.9: the offer to buy automatically, from the server. */
  auto: AutoOffer | null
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
  limitFrom: 'typed',
  auto: null,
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

export const isReady = (x: Draft) =>
  conflictOf(x) === null && (x.product ? x.amount !== null && !(x.autoBuy && x.maxPrice === null) : x.asWritten && x.freeText.trim() !== '')

/** What a row still needs before it can be saved, in words for the line under the button. Null when it is ready. */
export function needOf(x: Draft): string | null {
  const name = x.product?.name ?? (x.freeText || x.written)
  if (isReady(x)) return null
  if (conflictOf(x)) return `${name}: choose what happens with the one you already have`
  if (!x.product) return x.asWritten ? 'Write what you want' : `${name}: choose a product or keep it as you wrote it`
  if (x.amount === null) return `${name} needs an amount`
  return `${name} needs a highest price`
}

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
        limitFrom: x.autoBuy ? x.limitFrom : 'typed',
        neededBy: x.howOften === 'once' ? x.neededBy || null : null,
      }
    : { productId: null, freeText: x.freeText.trim(), freeAmount: x.freeAmount.trim() || null, amount: null, howOften: 'once', maxPrice: null, autoBuy: false, limitFrom: 'typed', neededBy: null }

/** M-3.6 */
export const ownListName: Record<Rhythm, string> = { weekly: 'My weekly list', every2Weeks: 'My 2-week list', every4Weeks: 'My 4-week list' }

/** Rows and ticks kept while the test card is saved on the provider's page, which comes back to /list (TECHNICAL.md 14.1). */
const listKey = 'ertad.list'
export const keepList = (kept: { drafts: Draft[]; delivery: DeliveryDraft | null }) => sessionStorage.setItem(listKey, JSON.stringify(kept))
export function keptList(): { drafts: Draft[]; delivery: DeliveryDraft | null } | null {
  const text = sessionStorage.getItem(listKey)
  return text ? JSON.parse(text) : null
}
export const hasKeptList = () => sessionStorage.getItem(listKey) !== null
export const forgetList = () => sessionStorage.removeItem(listKey)
