import { ButtonLink, EmptyState, Page } from '../../components/ui'

/** /s/:token: the private supplier links of version 1 are gone. Suppliers now have accounts. */
export default function OldLinkPage() {
  return (
    <Page title="This link no longer works" narrow>
      <EmptyState
        title="Suppliers now sign in with their own account"
        action={
          <>
            <ButtonLink kind="primary" to="/sign-in">
              Sign in
            </ButtonLink>
            <ButtonLink to="/sell">Sell to households</ButtonLink>
          </>
        }
      >
        Private price requests by link were replaced by live auctions. Sign in, or sign up as a supplier in a few minutes.
      </EmptyState>
    </Page>
  )
}
