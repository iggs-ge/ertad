import { Icon } from '../../components/icons'
import { Phone } from '../../components/member/parts'
import { buttonClass, ButtonLink, Page, Section } from '../../components/ui'
import { useMe } from '../../layouts/AppShell'
import { hours } from '../../lib/format'

/** /help: PRODUCT.md M-10.4. The contact comes from the admin's Settings. */
export default function HelpPage() {
  const { help, terms } = useMe()
  return (
    <Page title="Help" lead="Call or write to us." narrow>
      <div className="flex flex-wrap gap-2">
        <Phone button />
        <a href={`mailto:${help.email}`} className={buttonClass()}>
          <Icon name="messages" />
          Write to {help.email}
        </a>
      </div>
      <Section title="Often asked">
        <dl className="max-w-[65ch] space-y-4">
          {[
            ['Something is wrong with my goods', `Open the order and press “Report a problem”, until ${hours(terms.reportHours)} after it was confirmed. The supplier answers within ${hours(terms.supplierAnswerHours)}; without an answer you get the money back by itself.`],
            ['I cannot be at home', 'Call the supplier: its phone is on the order. If nobody is at home, it comes once more the next day in the same window.'],
            ['Money came back to my card', 'Money back is shown on the order: “on its way” until the payment provider has done it, then “refunded to your card”. In this version every payment is a test payment.'],
            ['What does Ertad cost me?', 'The price you see is all you pay. Suppliers pay Ertad out of their price.'],
            ['Is there a reminder to collect?', 'Yes. On the last day to collect a pickup order we remind you in the morning, here in the app. The supplier’s phone is on the order.'],
            ['I forgot my password', 'Press “Forgot your password” on the sign-in page. We make you a link that works once; ask for it here.'],
          ].map(([question, answer]) => (
            <div key={question}>
              <dt className="font-semibold">{question}</dt>
              <dd>{answer}</dd>
            </div>
          ))}
        </dl>
        <div className="mt-5">
          <ButtonLink to="/how">How it works</ButtonLink>
        </div>
      </Section>
    </Page>
  )
}
