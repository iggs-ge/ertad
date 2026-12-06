import { Tabs } from '../Tabs'

export const ListTabs = () => (
  <Tabs
    label="My list"
    tabs={[
      { to: '/list', text: 'Wishes' },
      { to: '/list/subscriptions', text: 'Subscriptions' },
    ]}
  />
)
