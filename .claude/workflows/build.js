export const meta = {
  name: 'build',
  description: 'Foundation, parallel building, then review, test and fix rounds until clean',
  whenToUse: 'After the workflow "plan", to build what docs/TECHNICAL.md describes',
  phases: [
    { title: 'Foundation', detail: 'design system, web scaffold, API types' },
    { title: 'Build', detail: 'backend, member side, operator and supplier side' },
    { title: 'Integrate', detail: 'run everything together against the real server' },
    { title: 'Review and fix', detail: 'code, design and testing in parallel, then fixes, until clean' },
  ],
}

const ROOT = (args && args.root) || 'C:/Users/giorg/OneDrive/Desktop/Personal/ertad'
const GOAL = (args && args.goal) || 'Version 1 as described in docs/PRODUCT.md'
const START = (args && args.startAt) || 'Foundation' // or 'Review and fix' for a new round on finished code
const MAX_ROUNDS = (args && args.rounds) || 3

const FINDINGS = {
  type: 'object',
  required: ['findings', 'checked', 'notChecked'],
  properties: {
    checked: { type: 'string' },
    notChecked: { type: 'string' },
    findings: {
      type: 'array',
      items: {
        type: 'object',
        required: ['severity', 'area', 'where', 'problem', 'evidence', 'fix'],
        properties: {
          severity: { enum: ['blocks', 'hurts', 'nice'] },
          area: { enum: ['backend', 'web'] },
          where: { type: 'string' },
          problem: { type: 'string' },
          evidence: { type: 'string' },
          fix: { type: 'string' },
        },
      },
    },
  },
}

const as = (role) =>
  `Project folder: ${ROOT}. Work only there (temporary files: C:/Users/giorg/ertad-tools/tmp). Read CLAUDE.md and .claude/agents/${role}.md first: that file is your role. Then docs/PRODUCT.md, docs/TECHNICAL.md and DESIGN.md as far as you need them, and the skills that your role names. Goal: ${GOAL}. Never commit, never change ../ge-deal-tracker, never touch the ports 5080, 5174 and 5433, never start other agents, never stop processes that you did not start. For a browser of your own use playwright-core from the npx cache (C:/Users/giorg/AppData/Local/npm-cache/_npx/9833c18b2d85bc59/node_modules/playwright-core) with {channel:'chrome', headless:true}. Do not use the shared browser tools.\n\n`

// A change of a built version: args.tasks = [{ role, label, prompt }] run in parallel, then the parts are joined.
if (START === 'Change') {
  phase('Build')
  const built = await parallel(args.tasks.map((t) => () => agent(as(t.role) + t.prompt, { label: t.label, phase: 'Build' })))
  phase('Integrate')
  await agent(
    as('frontend-developer') + `Put the parts of this change together on your own copy of the app (another port, own database, reset-demo), and walk the whole story of PRODUCT.md in a browser as every role. Fix every mismatch in web or backend. Update README.md. All tests, lint and builds must pass. Reports of the developers:\n${built.map((b) => b || '(no report)').join('\n---\n')}`,
    { label: 'frontend-developer: integrate' })
}

if (START === 'Foundation') {
  phase('Foundation')
  await agent(
    as('ux-designer') + 'Make the foundation of the web app that two developers will build on at the same time. 1. DESIGN.md: character, tokens, type, layout for phone and desk, components, motion, text rules, examples of the key screens. 2. web/: package.json with the versions of ../ge-deal-tracker/web (same tools), vite (dev port 5183, proxy /api to 127.0.0.1:5090), tsconfig, tests setup, index.html, icon and web manifest. 3. src/index.css with tokens, the shared components (you may adapt ui.tsx, forms, toast, icons, charts of ../ge-deal-tracker, but Ertad must have its own look), layouts for member (phone: bottom menu), operator and supplier link. 4. src/api: client, all types of the contract in TECHNICAL.md, query keys and hooks for all endpoints. 5. App.tsx with all routes, lazily loaded, each to its own page file with a placeholder, in pages/member, pages/operator, pages/supplier, so that the two developers never edit the same file. 6. Simple drawings for product categories as own SVG, no pictures from the internet. 7. A page /dev/kit only in development that shows the components; look at it in light and dark at 390 and 1440 px and improve until it looks like a finished product. lint, test and build must pass.',
    { label: 'ux-designer: foundation' })

  phase('Build')
  const built = await parallel([
    () => agent(as('backend-developer') + 'Build the complete backend: Ertad.sln, src/Ertad.Api, tests/Ertad.Tests, the migration, worker, demo seed with a reset command, scripts/start.ps1 and stop.ps1. Touch nothing in web/. Write the tests that TECHNICAL.md lists, with the worked example of PRODUCT.md as one of them. Build without warnings, all tests pass, then start the app on 5090 and walk the whole story with real HTTP requests as member, operator and supplier. Stop what you started. Answer with the results and all changes of the contract.', { label: 'backend-developer: build', phase: 'Build' }),
    () => agent(as('frontend-developer') + 'Build the whole member side: visitor and invited neighbour, sign-in, onboarding, home, wishes with the pasted list, groups, final offer, subscriptions, orders, savings, household, notifications. Only web/src/pages/member and components that only you use in web/src/components/member, with tests in web/tests/member. Another developer builds operator and supplier at the same time: change shared files only for a real need, in small steps. The backend is built at the same time: until it runs, use a mock of your own in web/dev/member that follows the contract. Look at all screens. Answer with what is done and what is open.', { label: 'frontend-developer: member', phase: 'Build' }),
    () => agent(as('frontend-developer') + 'Build the whole operator side and the supplier link: today, demand board, groups, requests for prices, comparing offers, bargaining, orders with pick list and collection, money, suppliers, catalogue, pickup points, problems, numbers, outbox; supplier: request, offer, counter-offer, order. Only web/src/pages/operator, web/src/pages/supplier and components that only you use in web/src/components/operator, with tests in web/tests/operator. Another developer builds the member side at the same time: change shared files only for a real need, in small steps. The backend is built at the same time: until it runs, use a mock of your own in web/dev/operator that follows the contract. Look at all screens. Answer with what is done and what is open.', { label: 'frontend-developer: operator', phase: 'Build' }),
  ])

  phase('Integrate')
  await agent(
    as('frontend-developer') + `Put the parts together. Build and start everything as CLAUDE.md says and walk the whole story of PRODUCT.md in a browser against the real server as member, supplier and operator. Fix every mismatch in web or backend, remove the mocks that nobody needs any more, write README.md (what it is, run, demo sign-in, settings, develop). All tests, lint and builds must pass. Leave the app running on 5090 with fresh demo data. Reports of the developers:\n${built.map((b) => b || '(no report)').join('\n---\n')}`,
    { label: 'frontend-developer: integrate' })
}

if (START === 'Change' || START === 'Foundation' || START === 'Review and fix') phase('Review and fix')
let previous = (args && args.previous) || [] // findings of an earlier run, to check that they are solved
let clean = false
for (let round = 1; round <= MAX_ROUNDS && !clean; round++) {
  const ask = (role, text) => () =>
    agent(
      as(role) + `Round ${round}. ${text} The app runs on http://127.0.0.1:5090 with demo data that the other reviewers use at the same time, so do not reset it. If you need to change time or break things, start a copy on another port with a database of your own and stop it afterwards. Do not change project files. ` +
        (previous.length ? `Reported before, check that they are really solved: ${JSON.stringify(previous.map(({ where, problem }) => ({ where, problem })))} ` : '') +
        'At most 15 findings, the most expensive first, each verified by you. An empty list is a good answer when it is true.',
      { label: `${role}: round ${round}`, phase: 'Review and fix', schema: FINDINGS })
  const results = await parallel([
    ask('code-reviewer', 'Review backend and web code for correctness of money and states, races, authorization and privacy, supplier links, worker, tests that cannot fail, needless complexity.'),
    ask('ux-designer', 'Review the running app by screenshots: all member screens at 390 px and 1440 px, operator at 1440 px, supplier link at 390 px, light and dark. Hierarchy, clarity, text, consistency with DESIGN.md, empty and error states, accessibility. Would a family choose this over the shop around the corner?'),
    ask('qa-tester', 'Test the acceptance criteria of PRODUCT.md in the browser across all roles, then the bad paths.'),
  ])
  const missing = results.filter((r) => !r).length
  const found = results.filter(Boolean).flatMap((r) => r.findings)
  const serious = found.filter((f) => f.severity !== 'nice')
  log(`Round ${round}: ${serious.length} serious, ${found.length - serious.length} small${missing ? `, ${missing} reviewer without an answer` : ''}`)
  previous = found
  clean = !serious.length && !missing
  if (!found.length) break
  const fix = (role, area) => {
    const mine = found.filter((f) => f.area === area)
    return mine.length
      ? agent(as(role) + `Fix these findings in ${area === 'web' ? 'web/' : 'src/ and tests/'}. Another developer fixes the other side at the same time. Check each one first, refuse what is wrong with a reason, find the cause and the same mistake elsewhere, add a test where one can catch it. All tests, lint and builds of your side must pass. Do not restart the app on 5090, that happens afterwards. Answer with one line for each finding.\n${JSON.stringify(mine, null, 1)}`, { label: `${role}: fix ${round}`, phase: 'Review and fix' })
      : null
  }
  const fixes = await parallel([async () => fix('backend-developer', 'backend'), async () => fix('frontend-developer', 'web')])
  await agent(
    as('scrum-master') + `Round ${round} of fixes is done. Run all tests, lint and builds. Restart the app with fresh demo data as CLAUDE.md says, check that it answers and that the main pages load without console errors. Repair small things that the two sides broke for each other. Update docs/HANDOFF.md (short: state, what was checked with results, not proven, next steps). Leave the app running.\nFindings: ${JSON.stringify(found.map(({ severity, where, problem }) => ({ severity, where, problem })))}\nAnswers: ${fixes.filter(Boolean).join('\n')}`,
    { label: `scrum-master: close ${round}`, phase: 'Review and fix' })
}
return { clean, lastFindings: previous }
