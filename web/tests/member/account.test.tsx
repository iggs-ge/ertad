import { screen, waitFor } from '@testing-library/react'
import { expect, test } from 'vitest'
import { areas } from './data'
import type { Session } from '../../src/api/types'
import { json, problem, renderApp, sessions, type Answers } from '../app'

const keti: Session = {
  ...sessions.member,
  user: { id: 5, name: 'Keti', role: 'member' },
}

function signedInBy(call: string, session: Session, recoveryCode: string | null = null): Answers {
  let now: Session = sessions.visitor
  return {
    'GET /session': () => now,
    [call]: () => ((now = session), recoveryCode === null ? session : { session, recoveryCode }),
  }
}

async function writeAccount(path: string, answers: Answers) {
  const app = renderApp(path, sessions.visitor, {
    'GET /areas': areas,
    ...answers,
  })
  await app.user.type(await screen.findByLabelText('Your first name'), 'Keti')
  await app.user.type(screen.getByLabelText('Email'), 'keti@example.com')
  await app.user.type(screen.getByLabelText('Password'), 'long enough 1')
  await app.user.click(screen.getByRole('button', { name: 'Next' }))
  return app
}

test('sign-up from a shared link: account, home, and back at the group with the form open', async () => {
  const { user, calls, address } = await writeAccount('/start?to=%2Fg%2Fpotatoes%3Fjoin%3D1', signedInBy('POST /account/sign-up', keti, 'k7Qm-2xTp-9bWe'))
  await user.click(await screen.findByLabelText(/Green Hill/))
  await user.type(screen.getByLabelText(/How many people/), '2')
  await user.click(screen.getByRole('button', { name: 'Make my account' }))
  // M-1, v5: no recovery code at sign-up; it waits until the first join or saved list. Straight on to the group.
  expect(screen.queryByText('k7Qm-2xTp-9bWe')).toBeNull()
  await waitFor(() => expect(address()).toBe('/g/potatoes?join=1'))
  const sent = calls.find((x) => x.path === '/account/sign-up')!
  expect(sent.body).toEqual({
    name: 'Keti',
    email: 'keti@example.com',
    password: 'long enough 1',
    household: { areaId: 1, kind: 'home', company: null, people: 2, hasBaby: false, hasPets: false },
  })
})

test('a used email goes back to the account, and nothing that was written is lost', async () => {
  const { user } = await writeAccount('/start', {
    'POST /account/sign-up': problem(409, 'emailInUse', 'This email has an account already.'),
  })
  await user.click(await screen.findByLabelText(/River Side/))
  await user.type(screen.getByLabelText(/How many people/), '3')
  await user.click(screen.getByRole('button', { name: 'Make my account' }))
  await screen.findByText(/has an account already/)
  expect(screen.getByLabelText<HTMLInputElement>('Email').value).toBe('keti@example.com')
  await user.click(screen.getByRole('button', { name: 'Next' }))
  expect((await screen.findByLabelText<HTMLInputElement>(/River Side/)).checked).toBe(true)
  expect(screen.getByLabelText<HTMLInputElement>(/How many people/).value).toBe('3')
})

test('without an area nothing can be saved', async () => {
  const { user, calls } = await writeAccount('/start', {})
  await user.click(await screen.findByLabelText('My area is not here'))
  await screen.findByText('Ertad works now in Green Hill and River Side')
  expect(screen.queryByRole('button', { name: 'Make my account' })).toBeNull()
  expect(calls.some((x) => x.method === 'POST')).toBe(false)
})

test('after sign-in the person is where they wanted to go, but never on another site', async () => {
  for (const [to, expected] of [
    ['/orders?all=1', '/orders?all=1'],
    ['//example.com', '/'],
    ['https://example.com', '/'],
  ]) {
    const { user, address, unmount } = renderApp(`/sign-in?to=${encodeURIComponent(to)}`, sessions.visitor, signedInBy('POST /account/sign-in', sessions.member))
    await user.type(await screen.findByLabelText('Email'), 'nino@example.com')
    await user.type(screen.getByLabelText('Password'), 'long enough 1')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))
    await waitFor(() => expect(address()).toBe(expected))
    unmount()
  }
})

test('a wrong password keeps the email, and too many tries say when to come back', async () => {
  let tries = 0
  const { user } = renderApp('/sign-in', sessions.visitor, {
    'POST /account/sign-in': () =>
      ++tries === 1
        ? problem(401, 'wrongSignIn', 'Email and password do not fit.')
        : json(
            {
              status: 429,
              title: '',
              detail: 'Too many tries.',
              code: 'tooManyTries',
              errors: null,
              retryAt: '2026-12-19T06:15:00Z',
              wish: null,
            },
            429,
          ),
  })
  await user.type(await screen.findByLabelText('Email'), 'nino@example.com')
  await user.type(screen.getByLabelText('Password'), 'wrong')
  await user.click(screen.getByRole('button', { name: 'Sign in' }))
  await screen.findByText('Email and password do not fit.')
  expect(screen.getByLabelText<HTMLInputElement>('Email').value).toBe('nino@example.com')
  await user.click(screen.getByRole('button', { name: 'Sign in' }))
  await screen.findByText(/Sat 19 Dec, 10:15/)
})

test('an old invitation says so', async () => {
  renderApp('/join/old', sessions.visitor, {
    'GET /invitations/old': problem(404, 'linkNotFound', 'This link no longer works. Ask for a new link.'),
  })
  await screen.findByText(/This link no longer works/)
  expect(screen.queryByRole('button', { name: /Join/ })).toBeNull()
})

test('a password link is asked once: saving uses it up and the page does not ask for it again (no 404)', async () => {
  const { user, calls, address } = renderApp('/password/tok', sessions.visitor, {
    'GET /password-links/tok': { name: 'Nino' },
    ...signedInBy('POST /account/password', sessions.member),
    'GET /member/home': problem(404, 'notFound', 'Not here.'),
  })
  await user.type(await screen.findByLabelText('New password'), 'a new long one')
  await user.click(screen.getByRole('button', { name: 'Save and sign in' }))
  await waitFor(() => expect(address()).not.toBe('/password/tok'))
  await new Promise((done) => setTimeout(done, 20))
  expect(calls.filter((x) => x.path === '/password-links/tok')).toHaveLength(1)
  expect(screen.queryByText('This link no longer works')).toBeNull()
})

test('M-14: a business sign-up says a wrong or used company ID once, at its field', async () => {
  let reply = problem(400, 'invalid', 'Please check the fields.', { 'household.company.code': ['The company ID has 9 digits.'] })
  const { user } = await writeAccount('/start', { 'POST /account/sign-up': () => reply })
  await user.click(await screen.findByText('A small business'))
  await user.click(screen.getByLabelText(/River Side/))
  await user.type(screen.getByLabelText(/Company name/), 'Test Cafe')
  await user.type(screen.getByLabelText(/Company ID/), '12345')
  await user.click(screen.getByRole('button', { name: 'Make my account' }))
  expect(await screen.findAllByText('The company ID has 9 digits.')).toHaveLength(1)
  expect(screen.queryByRole('alert')).toBeNull()
  reply = problem(409, 'companyCodeInUse', 'A business with this company ID is on Ertad already.')
  await user.click(screen.getByRole('button', { name: 'Make my account' }))
  expect(await screen.findAllByText('A business with this company ID is on Ertad already.')).toHaveLength(1)
  expect(screen.getByLabelText(/Company ID/).getAttribute('aria-invalid')).toBe('true')
})
