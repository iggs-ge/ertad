import type { ReactNode } from 'react'
import { Phone } from '../../components/member/parts'
import { ButtonLink, Page, Section } from '../../components/ui'
import { useMe } from '../../layouts/AppShell'
import { hours } from '../../lib/format'

/** /how: the questions of a careful customer, PRODUCT.md M-10.4. Rules R-1 to R-7 in plain words. */
export default function HowPage() {
  const { user, plusOn, terms } = useMe()
  const answer = hours(terms.answerHours)
  const report = hours(terms.reportHours)
  const questions: [string, ReactNode][] = [
    [
      'How do I say what I need?',
      <>
        <p>Press “I want” and write it as you like: “milk 4 l weekly, 2 kg rice”. You check the list before it is saved. If we do not have a thing yet, we look for it.</p>
        <p>Things that your home needs again and again become a subscription: every week, every 2 weeks or every 4 weeks.</p>
      </>,
    ],
    [
      'What does it cost?',
      <>
        <p>
          The price you see is all you pay for one unit: goods, delivery to your door or to the supplier’s pickup point, and taxes. Door and pickup cost the same. Nothing is added
          later.
        </p>
        <p>
          Suppliers compete for the order of all households together in a live auction. The lowest price wins, and it is never above the shop price or the highest prices that households
          gave.
        </p>
        <p>Suppliers pay Ertad out of their price.</p>
        {plusOn && <p>Plus is an optional membership: a part of what you pay for orders comes back to your card, for a fee every 30 days. Without it you pay the same prices.</p>}
      </>,
    ],
    [
      'When is money held and taken?',
      <>
        <p>When the auction ends you see the final price and pay on the page of the payment provider. The money is only held on your card, not taken.</p>
        <p>
          When we order, {answer} after the auction ended, the payment provider takes it into the supplier’s held account there. Until then you can change to no, and the hold is let go.
          From then until delivery the money waits in the supplier’s held account at the payment provider, not with Ertad.
        </p>
        <p>In this version there is only a test payment provider: no real money and no card numbers.</p>
      </>,
    ],
    [
      'Am I bound?',
      <>
        <p>Not by a wish, and not by joining a group. After the auction you have {answer} to pay or say no. No answer means no, and we buy nothing for you.</p>
        <p>You can also give a highest price and let us buy automatically at that price or less, with a saved test card. Then you still have {answer} to change it.</p>
        <p>After the order is placed you cannot cancel, except when the supplier changed and with it your day, time or place.</p>
      </>,
    ],
    [
      'Who delivers, and when?',
      <>
        <p>
          The supplier that won the auction. It brings the goods to your door in its time window, or you collect them at its pickup point. Its bid says the day, from two days before the
          delivery day of your area to that day.
        </p>
        <p>When the supplier accepts the order you get a delivery code of 6 digits. Give it to the supplier when you get your goods.</p>
        <p>We tell you each step here in the app. We send no email or SMS.</p>
      </>,
    ],
    [
      'What if it goes wrong?',
      <>
        <p>If you say no, or the group stops before the money is taken, the hold is let go.</p>
        <p>
          If the supplier cannot deliver, we ask the other suppliers of the auction at the same price. While we ask, you see until when. If none takes it, or the goods do not come, you
          get all of it back. If the new supplier delivers another way, you keep the order with one tap, or get all of it back.
        </p>
        <p>
          Money back shows on the order: “on its way” until the payment provider has done it, then “refunded to your card”. If it takes longer, we try again by ourselves; you do not
          need to do anything.
        </p>
        <p>
          If the supplier hands over less, you get back the missing part at once. If something is missing, damaged, wrong or bad, report it in the order within {report}. If the supplier
          accepts it, or does not answer in {hours(terms.supplierAnswerHours)}, you get the money back. It may offer a part instead, which you accept with one tap or decline.
        </p>
        <p>{terms.claimRule} A supplier that loses disputes to many households has its disputes decided in your favour.</p>
        <p>
          If you are not at home twice, or do not collect at the pickup point, the money is not returned. If you were there, tell us within {report} in the order. Questions: <Phone />.
        </p>
      </>,
    ],
    [
      'How do I stop?',
      <>
        <p>Leave a group with one button until the money is taken. Skip one delivery of a subscription, pause it or cancel it on its page. Nobody asks for a reason.</p>
        <p>You can delete your account in Household when no order is open. Then we erase your name, email, phone and address.</p>
      </>,
    ],
  ]
  return (
    <Page title="How it works" narrow>
      {questions.map(([title, text]) => (
        <Section key={title} title={title}>
          <div className="max-w-[65ch] space-y-2">{text}</div>
        </Section>
      ))}
      <div className="flex flex-wrap gap-2">
        {!user && (
          <ButtonLink kind="primary" to="/start">
            Start
          </ButtonLink>
        )}
        <ButtonLink to="/help">Ask us something else</ButtonLink>
      </div>
    </Page>
  )
}

