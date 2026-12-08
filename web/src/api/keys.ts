import type { Query } from './client'

/** `public`: what a visitor may ask too, like a group page. A signed-in person gets own data there, so it is asked again after each change. */
export type Side = 'public' | 'member' | 'payer' | 'supplier' | 'admin' | 'operator'

/** One key for each GET: the side, the path below it, the query. A change invalidates its whole side. */
export const keys = {
  session: ['session'] as const,
  side: (side: Side) => [side] as const,
  get: (side: Side, path: string, query: Query = {}) => [side, path, query] as const,
}
