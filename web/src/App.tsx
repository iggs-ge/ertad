import { lazy } from 'react'
import { Navigate, Route, Routes } from 'react-router'
import { ButtonLink, EmptyState, Page } from './components/ui'
import { AppShell, homeOf, MemberGate, RoleGate, useMe } from './layouts/AppShell'
import { v5Live } from './lib/v5'

// Routes as in TECHNICAL.md 2. Each page is a file of its own, loaded when it is opened. Supplier pages have an S and admin pages an A, because names repeat.

const HomePage = lazy(() => import('./pages/member/HomePage'))
const StartPage = lazy(() => import('./pages/member/StartPage'))
const SignInPage = lazy(() => import('./pages/member/SignInPage'))
const SignUpPage = lazy(() => import('./pages/member/SignUpPage'))
const GroupPage = lazy(() => import('./pages/member/GroupPage'))
const JoinPage = lazy(() => import('./pages/member/JoinPage'))
const PasswordPage = lazy(() => import('./pages/member/PasswordPage'))
const RecoverPage = lazy(() => import('./pages/member/RecoverPage'))
const HowPage = lazy(() => import('./pages/member/HowPage'))
const HelpPage = lazy(() => import('./pages/member/HelpPage'))
const GroupsPage = lazy(() => import('./pages/member/GroupsPage'))
const WantPage = lazy(() => import('./pages/member/WantPage'))
const WishesPage = lazy(() => import('./pages/member/WishesPage'))
const SubscriptionsPage = lazy(() => import('./pages/member/SubscriptionsPage'))
const BasketPage = lazy(() => import('./pages/member/BasketPage'))
const SubscriptionPage = lazy(() => import('./pages/member/SubscriptionPage'))
const PayPage = lazy(() => import('./pages/member/PayPage'))
const PlusPage = lazy(() => import('./pages/member/PlusPage'))
const OrdersPage = lazy(() => import('./pages/member/OrdersPage'))
const OrderPage = lazy(() => import('./pages/member/OrderPage'))
const SavingsPage = lazy(() => import('./pages/member/SavingsPage'))
const HouseholdPage = lazy(() => import('./pages/member/HouseholdPage'))
const NotificationsPage = lazy(() => import('./pages/member/NotificationsPage'))
const CaptainPage = lazy(() => import('./pages/member/CaptainPage'))
const ReceiptPage = lazy(() => import('./pages/member/ReceiptPage'))

const PayerHomePage = lazy(() => import('./pages/payer/PayerHomePage'))
const PayerHouseholdPage = lazy(() => import('./pages/payer/PayerHouseholdPage'))
const PayerPayPage = lazy(() => import('./pages/payer/PayerPayPage'))
const PayerOrdersPage = lazy(() => import('./pages/payer/PayerOrdersPage'))
const PayerOrderPage = lazy(() => import('./pages/payer/PayerOrderPage'))
const PayerSavingsPage = lazy(() => import('./pages/payer/PayerSavingsPage'))
const PayerCardPage = lazy(() => import('./pages/payer/PayerCardPage'))

const SellPage = lazy(() => import('./pages/public/SellPage'))
const SupplierProfilePage = lazy(() => import('./pages/public/SupplierProfilePage'))
const SellSignUpPage = lazy(() => import('./pages/public/SellSignUpPage'))
const SharePage = lazy(() => import('./pages/public/SharePage'))
const PricesPage = lazy(() => import('./pages/public/PricesPage'))
const SendHomePage = lazy(() => import('./pages/public/SendHomePage'))
const SendHomeTokenPage = lazy(() => import('./pages/public/SendHomeTokenPage'))
const TestPayPage = lazy(() => import('./pages/public/TestPayPage'))

const SAuctionsPage = lazy(() => import('./pages/supplier/AuctionsPage'))
const SAuctionPage = lazy(() => import('./pages/supplier/AuctionPage'))
const SOrdersPage = lazy(() => import('./pages/supplier/OrdersPage'))
const SOrderPage = lazy(() => import('./pages/supplier/OrderPage'))
const SHandoverPage = lazy(() => import('./pages/supplier/HandoverPage'))
const SProblemsPage = lazy(() => import('./pages/supplier/ProblemsPage'))
const SMoneyPage = lazy(() => import('./pages/supplier/MoneyPage'))
const SProfilePage = lazy(() => import('./pages/supplier/ProfilePage'))
const SPriceListPage = lazy(() => import('./pages/supplier/PriceListPage'))
const SDeliveriesPage = lazy(() => import('./pages/supplier/DeliveriesPage'))
const SForecastPage = lazy(() => import('./pages/supplier/ForecastPage'))

const AOverviewPage = lazy(() => import('./pages/admin/OverviewPage'))
const ACasesPage = lazy(() => import('./pages/admin/CasesPage'))
const ASuppliersPage = lazy(() => import('./pages/admin/SuppliersPage'))
const ASupplierPage = lazy(() => import('./pages/admin/SupplierPage'))
const ACataloguePage = lazy(() => import('./pages/admin/CataloguePage'))
const AAreasPage = lazy(() => import('./pages/admin/AreasPage'))
const APaymentsPage = lazy(() => import('./pages/admin/PaymentsPage'))
const ASettingsPage = lazy(() => import('./pages/admin/SettingsPage'))
const ASeasonsPage = lazy(() => import('./pages/admin/SeasonsPage'))
const AHouseholdPage = lazy(() => import('./pages/admin/HouseholdPage'))

// In a build this is false, and the page with all its examples is not in it.
const KitPage = import.meta.env.DEV ? lazy(() => import('./pages/dev/KitPage')) : null

export function App() {
  return (
    <Routes>
      <Route element={<AppShell />}>
        <Route index element={<Front />} />
        <Route path="sign-in" element={<SignInPage />} />
        <Route path="start" element={<SignUpPage />} />
        <Route path="g/:code" element={<GroupPage />} />
        <Route path="join/:token" element={<JoinPage />} />
        <Route path="password/:token" element={<PasswordPage />} />
        <Route path="recover" element={<RecoverPage />} />
        <Route path="how" element={<HowPage />} />
        <Route path="help" element={<HelpPage />} />
        <Route path="prices" element={<PricesPage />} />
        {v5Live && (
          <>
            <Route path="send-home" element={<SendHomePage />} />
            <Route path="send-home/:token" element={<SendHomeTokenPage />} />
          </>
        )}

        <Route element={<MemberGate withoutHousehold orSupplier />}>
          <Route path="notifications" element={<NotificationsPage />} />
        </Route>
        <Route element={<MemberGate />}>
          <Route path="groups" element={<GroupsPage />} />
          <Route path="want" element={<WantPage />} />
          <Route path="list" element={<WishesPage />} />
          <Route path="list/subscriptions" element={<SubscriptionsPage />} />
          <Route path="baskets/:id" element={<BasketPage />} />
          <Route path="subscriptions/:id" element={<SubscriptionPage />} />
          <Route path="pay" element={<PayPage />} />
          <Route path="orders" element={<OrdersPage />} />
          <Route path="orders/:id" element={<OrderPage />} />
          <Route path="savings" element={<SavingsPage />} />
          <Route path="household" element={<HouseholdPage />} />
          <Route path="plus" element={<PlusPage />} />
          {v5Live && <Route path="captain" element={<CaptainPage />} />}
          {v5Live && <Route path="receipt" element={<ReceiptPage />} />}
        </Route>

        {v5Live && (
        <Route element={<RoleGate only="payer" />}>
          <Route path="payer" element={<PayerHomePage />} />
          <Route path="payer/card" element={<PayerCardPage />} />
          <Route path="payer/h/:householdId" element={<PayerHouseholdPage />} />
          <Route path="payer/h/:householdId/pay" element={<PayerPayPage />} />
          <Route path="payer/h/:householdId/orders" element={<PayerOrdersPage />} />
          <Route path="payer/h/:householdId/orders/:orderId" element={<PayerOrderPage />} />
          <Route path="payer/h/:householdId/savings" element={<PayerSavingsPage />} />
        </Route>
        )}

        <Route path="sell" element={<SellPage />} />
        <Route path="suppliers/:id" element={<SupplierProfilePage />} />
        <Route path="sell/sign-up" element={<SellSignUpPage />} />
        <Route path="s/:token" element={<SharePage />} />
        <Route path="test-pay/:id" element={<TestPayPage />} />

        <Route element={<RoleGate only="supplier" />}>
          <Route path="supplier" element={<SAuctionsPage />} />
          <Route path="supplier/auctions/:groupId" element={<SAuctionPage />} />
          <Route path="supplier/orders" element={<SOrdersPage />} />
          <Route path="supplier/orders/:id" element={<SOrderPage />} />
          <Route path="supplier/handover" element={<SHandoverPage />} />
          <Route path="supplier/problems" element={<SProblemsPage />} />
          <Route path="supplier/money" element={<SMoneyPage />} />
          <Route path="supplier/profile" element={<SProfilePage />} />
          <Route path="supplier/price-list" element={<SPriceListPage />} />
          <Route path="supplier/deliveries" element={<SDeliveriesPage />} />
          {v5Live && <Route path="supplier/forecast" element={<SForecastPage />} />}
        </Route>

        <Route element={<RoleGate only="admin" />}>
          <Route path="admin" element={<AOverviewPage />} />
          <Route path="admin/cases" element={<ACasesPage />} />
          <Route path="admin/suppliers" element={<ASuppliersPage />} />
          <Route path="admin/suppliers/:id" element={<ASupplierPage />} />
          <Route path="admin/catalogue" element={<ACataloguePage />} />
          <Route path="admin/areas" element={<AAreasPage />} />
          <Route path="admin/payments" element={<APaymentsPage />} />
          <Route path="admin/settings" element={<ASettingsPage />} />
          {v5Live && <Route path="admin/seasons" element={<ASeasonsPage />} />}
          <Route path="admin/households/:id" element={<AHouseholdPage />} />
        </Route>

        <Route path="*" element={<UnknownPage />} />
      </Route>
      {KitPage && <Route path="dev/kit/:view?" element={<KitPage />} />}
    </Routes>
  )
}

/** "/" is the start page for visitors and Home for members. */
function Front() {
  const { user, household } = useMe()
  if (!user) return <StartPage />
  if (user.role !== 'member') return <Navigate replace to={homeOf(user.role)} />
  return household ? <HomePage /> : <Navigate replace to="/start" />
}

function UnknownPage() {
  return (
    <Page title="There is no page at this address" narrow>
      <EmptyState title="Perhaps the link is old or was cut off" action={<ButtonLink to="/">Go to the start</ButtonLink>} />
    </Page>
  )
}
