import { spawnSync } from 'node:child_process'
import { mkdtempSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join, resolve } from 'node:path'
import { expect, test } from 'vitest'

// TECHNICAL.md 17: the answers that the server tests keep in tests/fixtures must fit the types of src/api/types.ts.
// They are written as object literals, so the compiler also finds a field that the types do not know.
const types: Record<string, string> = {
  session: 'T.Session',
  'session-supplier': 'T.Session',
  'session-visitor': 'T.Session',
  start: 'T.StartPage',
  prices: 'T.PricesPage',
  share: 'T.SharePage',
  areas: 'T.Area[]',
  'group-page-member': 'T.GroupPage',
  'group-page-visitor': 'T.GroupPage',
  'group-page-supplier': 'T.GroupPage',
  'product-hits': 'T.ProductHit[]',
  'supplier-profile': 'T.SupplierProfile',
  'sell-terms': 'T.SupplierTerms',
  'sell-demand': 'T.SellDemand',
  home: 'T.HomePage',
  'group-cards': 'T.GroupCard[]',
  'wish-lists': '{ needAnswer: T.Wish[]; active: T.Wish[]; ended: T.Wish[] }',
  'possible-day': 'T.PossibleDay',
  'possible-day-season': 'T.PossibleDay',
  pay: 'T.PayPage',
  baskets: 'T.Basket[]',
  basket: 'T.Basket',
  subscriptions: 'T.SubscriptionCard[]',
  'first-days': 'Record<T.Rhythm, T.Day>',
  subscription: 'T.SubscriptionPage',
  'order-lists': 'T.OrdersPage',
  'order-page': 'T.OrderPage',
  'order-page-captain-dispute': 'T.OrderPage',
  again: 'T.ListRow[]',
  savings: 'T.SavingsPage',
  'savings-lines': 'T.SavingsLine[]',
  household: 'T.HouseholdPage',
  'household-captain': 'T.HouseholdPage',
  captain: 'T.CaptainAnswer',
  'captain-none': 'T.CaptainAnswer',
  'area-change': 'T.AreaChange',
  plus: 'T.PlusPage',
  account: '{ refused: string | null; texts: string[] }',
  notifications: 'T.Notification[]',
  'test-checkout': 'T.TestCheckout',
  auctions: 'T.AuctionsPage',
  'auction-page': 'T.AuctionPage',
  'supplier-order-lists': '{ toAccept: T.SupplierOrderRow[]; active: T.SupplierOrderRow[]; past: T.SupplierOrderRow[]; waitingForPayout: T.SupplierOrderRow[] }',
  'supplier-order-page': 'T.SupplierOrderPage',
  'supplier-problems': 'T.SupplierProblems',
  'supplier-problems-captain': 'T.SupplierProblems',
  'supplier-money': 'T.SupplierMoney',
  'supplier-money-early': 'T.SupplierMoney',
  'supplier-profile-own': 'T.SupplierOwnProfile',
  'supplier-notifications': 'T.Notification[]',
  'price-list': 'T.PriceListPage',
  'supplier-drops': 'T.DropList',
  'code-hit': 'T.CodeHit',
  overview: 'T.Overview',
  cases: 'T.Case[]',
  'admin-suppliers': 'T.AdminSupplierRow[]',
  'admin-supplier': 'T.AdminSupplier',
  'admin-household': 'T.AdminHousehold',
  categories: 'T.CategoryRow[]',
  products: 'T.ProductRow[]',
  'shop-prices': 'T.ShopPriceRow[]',
  'basket-rows': 'T.BasketRow[]',
  'area-rows': 'T.AreaRow[]',
  payments: 'T.PaymentsPage',
  'payments-captain-dispute': 'T.PaymentsPage',
  'payments-day': 'T.PaymentsPage',
  settings: 'T.Settings',
  // Owner feature 1, payer abroad (14.5)
  'session-payer': 'T.Session',
  'household-payer': 'T.PayerBox',
  'payer-home': 'T.PayerHome',
  'payer-household': 'T.PayerHousehold',
  'payer-orders': 'T.PayerOrders',
  'payer-order': 'T.OrderPage',
  'payer-savings': 'T.SavingsPage',
  'payer-pay': 'T.PayPage',
  'payer-notifications': 'T.Notification[]',
  'household-tamar': 'T.HouseholdPage',
  'pay-tamar': 'T.PayPage',
  // Owner feature 4, business households (8.13)
  'session-business': 'T.Session',
  'household-business': 'T.HouseholdPage',
  'plus-business': 'T.PlusPage',
  'plus-tamar': 'T.PlusPage',
  'order-page-business': 'T.OrderPage',
  'group-page-business': 'T.GroupPage',
  'auctions-business': 'T.AuctionsPage',
  'supplier-order-page-business': 'T.SupplierOrderPage',
  'supplier-drops-business': 'T.DropList',
  'wish-lists-business': '{ needAnswer: T.Wish[]; active: T.Wish[]; ended: T.Wish[] }',
  'auction-page-business': 'T.AuctionPage',
  // Owner feature 2, services with visit windows (8.11)
  'wish-lists-service': '{ needAnswer: T.Wish[]; active: T.Wish[]; ended: T.Wish[] }',
  'pay-service': 'T.PayPage',
  'pay-service-full': 'T.PayPage',
  'order-page-service': 'T.OrderPage',
  'supplier-order-page-service': 'T.SupplierOrderPage',
  'auction-page-service': 'T.AuctionPage',
  'group-page-service': 'T.GroupPage',
  'price-list-service': 'T.PriceListPage',
  // Owner feature 3, seasonal events (8.12)
  'seasons': 'T.SeasonRow[]',
  'wish-lists-season': '{ needAnswer: T.Wish[]; active: T.Wish[]; ended: T.Wish[] }',
  'group-page-season': 'T.GroupPage',
  // Owner feature 8, demand forecast (15.2)
  forecast: 'T.Forecast',
  'forecast-free': 'T.Forecast',
  // Owner feature 10, receipts (14.7)
  'receipt-check': 'T.ReceiptCheck',
}


test('the answers of the server fit types.ts', () => {
  const fixtures = resolve('../tests/fixtures')
  expect(readdirSync(fixtures).toSorted()).toEqual(Object.keys(types).map((x) => `${x}.json`).toSorted())
  const folder = mkdtempSync(join(tmpdir(), 'ertad-contract-'))
  try {
    const file = join(folder, 'contract.ts')
    const answers = Object.entries(types).map(([name, type]) => `export const ${name.replaceAll('-', '_')}: ${type} = ${readFileSync(join(fixtures, `${name}.json`), 'utf8')}`)
    writeFileSync(file, [`import type * as T from ${JSON.stringify(resolve('src/api/types'))}`, ...answers].join('\n'))
    const { stdout, stderr } = spawnSync(process.execPath, [resolve('node_modules/typescript/bin/tsc'), '--ignoreConfig', '--noEmit', '--strict', '--target', 'ES2023', '--module', 'ESNext', '--moduleResolution', 'bundler', file], { encoding: 'utf8' })
    expect(stdout + stderr).toBe('')
  } finally {
    rmSync(folder, { recursive: true })
  }
})
