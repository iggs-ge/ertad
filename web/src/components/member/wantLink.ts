import type { Amount, Product, Wish } from '../../api/types'

// "Wish for this" and "Wish again" open /want with the values filled in. There is no call for one product, so its name finds it.

export function wantProduct(product: Product, { amount, maxPrice }: { amount?: Amount | null; maxPrice?: number | null } = {}) {
  const query = new URLSearchParams({ product: String(product.id), name: product.name })
  if (amount) query.set('amount', String(amount))
  if (maxPrice) query.set('max', String(maxPrice))
  return `/want?${query}`
}

export const wantAgain = (wish: Wish) =>
  wish.product ? wantProduct(wish.product, wish) : `/want?${new URLSearchParams({ text: [wish.freeText, wish.freeAmount].filter(Boolean).join(' ') })}`
