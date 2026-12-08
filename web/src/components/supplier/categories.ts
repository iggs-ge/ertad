import { useSession } from '../../api/account'
import type { Category, CategoryInfo } from '../../api/types'

/**
 * Categories are data (A-4): their names and kinds come from `Session.categories`, in seeded order, not from code.
 * An unknown key shows as itself, so a category added a moment ago is never blank.
 */
export function useCategoryInfo() {
  const list: CategoryInfo[] = useSession().data?.categories ?? []
  const name = (key: Category) => list.find((x) => x.key === key)?.name ?? key
  return { list, name }
}
