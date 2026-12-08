import { drawingOf } from '../../components/drawings'
import { CATEGORIES, categoryName } from '../../lib/labels'
import type { Category, CategoryInfo, GroupPage, Household, Product, Terms } from '../../api/types'

// Version 5 parts of made-up sessions and products, shared by the kit, the member mock (dev/member) and the tests. All made up.

export const terms: Terms = {
  answerHours: 24,
  reportHours: 48,
  supplierAnswerHours: 24,
  partAnswerHours: 24,
  confirmWithoutCodeHours: 48,
  cancelAfterTakeoverHours: 24,
  handOnHours: 24,
  collectDays: 3,
  decideDays: 3,
  claimRule:
    'If the supplier disputes it, your claim record decides after 3 days: you get it back in full if you had at most 1 refunded dispute in the last 90 days, half with 2, and nothing with 3 or more.',
}

export const categories: CategoryInfo[] = CATEGORIES.map((key) => ({ key, name: categoryName[key], kind: key === 'homeServices' ? 'service' : 'goods', drawing: drawingOf(key) }))

/** The v5 fields of a product of this category: a service of Home services is grouped by street, everything else by area. */
export const productV5 = (category: Category): Pick<Product, 'kind' | 'groupsBy' | 'drawing' | 'season'> => ({
  kind: category === 'homeServices' ? 'service' : 'goods',
  groupsBy: category === 'homeServices' ? 'street' : 'area',
  drawing: drawingOf(category),
  season: null,
})

export const householdV5: Pick<Household, 'kind' | 'buildingName' | 'isCaptain' | 'hasPayer' | 'recoveryDue'> = {
  kind: 'home',
  buildingName: null,
  isCaptain: false,
  hasPayer: false,
  recoveryDue: false,
}

/** The v5 fields of a group card in the plain case: enough households, goods, no season. */
export const groupV5 = { few: false, weak: null, place: null, season: null, windows: null } as const
/** The v5 fields of a group page: door and pickup, nothing to add. */
export const groupPageV5: Pick<GroupPage, 'joinText' | 'ways'> = {
  joinText: null,
  ways: [
    { way: 'door', text: 'To your door' },
    { way: 'pickup', text: 'Collect at the pickup point' },
  ],
}
