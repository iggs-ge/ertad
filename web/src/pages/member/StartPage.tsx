import { useEffect } from 'react'
import { useStart } from '../../api/account'
import { GroupCards } from '../../components/member/GroupCards'
import { Icon } from '../../components/icons'
import { Link } from 'react-router'
import { ButtonLink, linkClass, Loaded, Section } from '../../components/ui'
import { day } from '../../lib/format'

/** / for visitors: PRODUCT.md M-1.1 */
export default function StartPage() {
  const start = useStart()
  useEffect(() => {
    document.title = 'Ertad – buy together with your neighbours'
  }, [])
  return (
    <div className="space-y-10 lg:space-y-14">
      {/* The wall of the header goes on to the edges of the window. A shadow does not make the page wider, a margin would. */}
      <section className="-mt-5 bg-wall pt-8 pb-9 text-on-wall [box-shadow:0_0_0_100vmax_var(--color-wall)] [clip-path:inset(0_-100vmax)] lg:-mt-9 lg:pt-16 lg:pb-14">
        <h1 className="max-w-[18ch] text-[2.25rem] leading-[1.1] font-semibold tracking-[-0.02em] lg:text-[3.5rem]">Buy together with your neighbours</h1>
        <p className="mt-4 max-w-[52ch] text-lg text-on-wall-soft lg:text-xl">
          Say what your home needs. Ertad adds up the wishes of many households, and suppliers compete in a live auction for the order of all of you. The supplier brings it to your door or to its pickup point.
        </p>
        <div className="mt-6 flex flex-wrap gap-3">
          <ButtonLink to="/start" className="!border-transparent !bg-on-wall !px-6 !text-wall-ink hover:!bg-on-wall-soft">
            Start
          </ButtonLink>
          <ButtonLink to="/how" className="!border-on-wall-soft !bg-transparent !text-on-wall hover:!bg-wall-more">
            How it works
          </ButtonLink>
        </div>
        <ul className="mt-8 grid gap-x-10 gap-y-3 sm:grid-cols-3 lg:mt-12">
          {[
            'Suppliers compete for your order. The lowest price wins.',
            'The price you see is all you pay. Nothing is added later.',
            'Money is only held when you say yes. When we order, it waits at the payment provider until delivery. Joining does not bind you.',
          ].map((x) => (
            <li key={x} className="flex gap-2.5">
              <Icon name="check" className="mt-0.5 text-on-wall-soft" />
              <span>{x}</span>
            </li>
          ))}
        </ul>
      </section>
      <Loaded query={start}>
        {({ groups, areas, line, firstDelivery }) => (
          <div className="space-y-10 lg:space-y-14">
            <div className="space-y-2">
              {/* The link to /prices does not wait for `line`, which today's server does not send (v5). */}
              <p className="text-lg font-medium">
                {line && <>{line.text} </>}
                <Link to="/prices" className={linkClass}>
                  See what neighbours paid last week
                </Link>
              </p>
              {firstDelivery && <p className="text-muted">{firstDelivery}</p>}
              <p>
                Living abroad?{' '}
                <Link to="/send-home" className={linkClass}>
                  Pay for your family’s shopping at home
                </Link>
              </p>
            </div>
            {groups.length > 0 && (
              <Section title="Neighbours are buying now" hint="Each lit window is one household that has joined.">
                <GroupCards groups={groups} showArea={areas.length > 1} />
              </Section>
            )}
            {areas.length > 0 && (
              <Section title="Where Ertad works">
                <ul className="grid gap-x-10 gap-y-4 sm:grid-cols-2 lg:grid-cols-3">
                  {areas.map((x) => (
                    <li key={x.id}>
                      <p className="text-lg font-semibold">{x.name}</p>
                      <p className="text-muted">Next delivery {day(x.nextDeliveryDay)}, then every week</p>
                    </li>
                  ))}
                </ul>
              </Section>
            )}
          </div>
        )}
      </Loaded>
    </div>
  )
}
