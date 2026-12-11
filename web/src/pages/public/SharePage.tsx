import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { useSharePage } from '../../api/account'
import { ApiError } from '../../api/client'
import type { SharePage as Share } from '../../api/types'
import { ProductTile } from '../../components/drawings'
import { Windows } from '../../components/group'
import { CopyField } from '../../components/share'
import { ActionError, Button, ButtonLink, EmptyState, linkClass, Loaded, Page } from '../../components/ui'
import { useMe } from '../../layouts/AppShell'
import { amount } from '../../lib/format'
import { downloadCard } from '../../lib/shareCard'

/**
 * /s/:code: PRODUCT.md M-15, TECHNICAL 13.2. A group's share page: Copy link, Copy text, Download picture (the 1200 × 630 card as a PNG).
 * An unknown or ended code says the group has ended. The v1 supplier links that also used /s/ have no record left to tell them apart,
 * so that page has one line for a supplier too.
 */
export default function SharePage() {
  const { token = '' } = useParams()
  const share = useSharePage(token)
  const { user } = useMe()
  if (share.error instanceof ApiError && share.error.status === 404) return <Ended signedIn={user !== null} />
  return (
    <Page title={share.data ? `${share.data.product.name} in ${share.data.place}` : 'Buy together'} narrow>
      <Loaded query={share}>{(x) => <Content share={x} />}</Loaded>
    </Page>
  )
}

/** A share link of a group that ended, or a code that is not right: where to go from here, never the supplier text first. */
function Ended({ signedIn }: { signedIn: boolean }) {
  return (
    <Page title="This group has ended" narrow>
      <EmptyState
        title="Your neighbours may have a new one"
        action={signedIn ? <ButtonLink kind="primary" to="/groups">See the groups</ButtonLink> : <ButtonLink kind="primary" to="/">See what neighbours buy</ButtonLink>}
      >
        The link is old or was cut off. Groups open again for things people want.
      </EmptyState>
      <p className="text-[15px] text-muted">
        A supplier with an old price-request link? Those were replaced by live auctions: <Link to="/sign-in" className={linkClass}>sign in</Link>.
      </p>
    </Page>
  )
}

function Content({ share }: { share: Share }) {
  const { user } = useMe()
  const [copied, setCopied] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>(null)
  return (
    <div className="space-y-8">
      <div className="overflow-hidden rounded-xl border border-line bg-surface">
        <div className="flex items-start gap-4 p-4 sm:p-5">
          <ProductTile product={share.product} className="size-16" />
          <div className="min-w-0 space-y-1">
            {/* The households stand once, in the strip of windows below (5.1 final check: the count was said twice). */}
            <p className="text-lg font-semibold">{share.quantity === null ? 'Neighbours are buying together' : `${amount(share.quantity, share.product.unit)} wanted together`}</p>
            <p>{share.endsText}</p>
            {share.lastText && <p className="text-[15px] text-muted">{share.lastText}</p>}
          </div>
        </div>
        <Windows households={share.households} />
      </div>
      <ButtonLink kind="primary" to={user ? `/g/${share.code}` : `/start?group=${share.code}`}>
        {user ? 'See the group' : 'Join your neighbours'}
      </ButtonLink>
      <section aria-labelledby="share-title" className="space-y-4">
        <h2 id="share-title" className="text-xl font-semibold">
          Share it
        </h2>
        <CopyField label="Link" value={share.link} />
        <div className="flex flex-wrap gap-2">
          {/* The server's one line already ends with the link (TECHNICAL SharePage.text). */}
          <Button
            icon="copy"
            onClick={() =>
              void navigator.clipboard.writeText(share.text).then(
                () => setCopied(true),
                (x: unknown) => setError(x),
              )
            }
          >
            {copied ? 'Text copied' : 'Copy text'}
          </Button>
          <Button
            icon="download"
            busy={busy}
            onClick={() => {
              setBusy(true)
              setError(null)
              downloadCard(share.cardPath, share.code)
                .catch((x: unknown) => setError(x))
                .finally(() => setBusy(false))
            }}
          >
            Download picture
          </Button>
        </div>
        <ActionError error={error} />
        <p className="text-[15px] text-muted">{share.previewNote}</p>
      </section>
    </div>
  )
}
