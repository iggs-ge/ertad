import type { Category, Drawing, Product } from '../../api/types'
import { paths } from './paths'

// G-17: our own drawings, one per product family (`Product.drawing`), flat shapes on a painted wall, 64 px grid.
// A family without a drawing gets the neutral tile with the first letter, never a picture of something else.

export const DRAWINGS = Object.keys(paths) as Exclude<Drawing, 'letter'>[]

/** The categories of version 3 and 5 with their drawing; for places that only know a category key (Session.categories is the source). */
const byCategory: Record<string, Drawing> = {
  foodBasics: 'grains',
  freshProduce: 'rootVeg',
  dairyBreakfast: 'dairy',
  cleaning: 'cleaning',
  baby: 'baby',
  pets: 'pets',
  homeElectronics: 'electronics',
  homeServices: 'service',
  fuelWater: 'fuel',
  feastsSchool: 'feast',
}
export const drawingOf = (category: Category): Drawing => byCategory[category] ?? 'letter'

/** Says at a glance what kind of product it is. The name always stands beside it, so it is silent for screen readers. */
export function DrawingTile({ drawing, name, className = 'size-14' }: { drawing: Drawing | string; name: string; className?: string }) {
  const known = (DRAWINGS as string[]).includes(drawing) ? (drawing as Exclude<Drawing, 'letter'>) : null
  return (
    <span
      aria-hidden="true"
      data-drawing={known ?? 'letter'}
      style={{ background: `var(--tile-${known ?? 'letter'})` }}
      className={`grid shrink-0 place-items-center overflow-hidden rounded-lg ${className}`}
    >
      {known ? (
        <svg viewBox="0 0 64 64" className="size-[82%]">
          {paths[known]}
        </svg>
      ) : (
        <span className="text-[1.6em] font-semibold leading-none text-muted">{(name.trim()[0] ?? '?').toLocaleUpperCase()}</span>
      )}
    </span>
  )
}

/** A category's tile, where only the key is known (supplier and admin lists). */
export const CategoryTile = ({ category, name = category, className }: { category: Category; name?: string; className?: string }) => (
  <DrawingTile drawing={drawingOf(category)} name={name} className={className} />
)

/** A product's tile: its own drawing (`Product.drawing`), else the letter. */
export const ProductTile = ({ product, className }: { product: Product; className?: string }) => (
  <DrawingTile drawing={product.drawing} name={product.name} className={className} />
)
