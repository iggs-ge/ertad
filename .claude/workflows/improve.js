export const meta = {
  name: 'improve',
  description: 'Whole team: find product, business and code gaps, decide, plan, build, review and fix, then write the docs set and the demo video',
  whenToUse: 'To take the built version of Ertad further without a new brief: gaps, business model, fixes',
  phases: [
    { title: 'Discover', detail: 'six lenses look for gaps in the running product, the business and the code' },
    { title: 'Decide', detail: 'product owner chooses the scope and changes the product plan; households, suppliers and money side challenge it' },
    { title: 'Technical plan', detail: 'architect changes the contract and splits the work' },
    { title: 'Build', detail: 'developers build the parts in parallel, one integrates' },
    { title: 'Review and fix', detail: 'code, design and testing in parallel, then fixes, until clean' },
    { title: 'Final check', detail: 'every check and the whole story by clicks on a fresh copy' },
    { title: 'Docs', detail: 'product, business, system design and technical flows to read, reviewed by a newcomer and against the code' },
    { title: 'Demo', detail: 'narrated demo video of the new version' },
  ],
}

const ROOT = 'C:/Users/giorg/OneDrive/Desktop/Personal/ertad'
const FINISH = (args && args.finish) || [] // finish mode: [{ name, prompt }] instead of discover and decide
const CYCLES = FINISH.length ? 0 : (args && args.cycles) || 1 // discover → build → review, repeated on the improved product
const ROUNDS = (args && args.rounds) || 3
const SCOPE = (args && args.scope) || 12 // most items built per cycle
const VERSION = (args && args.version) || '3'
const FOCUS = (args && args.focus) || 'No hosting or production work now: we are in building mode.'
const DOCS = (args && args.docs) !== false
const VIDEO = (args && args.video) !== false
const DOCS_EXTRA = (args && args.docsExtra) || ''
const EXTRA_LENSES = (args && args.lenses) || [] // more discovery lenses: [{ role, name, text }]
const COPY = 'C:/Users/giorg/ertad-tools/review/copy.sh'

// Every agent that needs a running app makes its own copy on its own port and stops it at the end.
const PORTS = { 'ux-designer': 5095, 'qa-tester': 5094, integrate: 5086, 'scrum-master': 5091, 'demo-producer': 5092, docs: 5089, discover: 5088 }
const app = (name, port) =>
  `For a running app make your own copy: \`bash ${COPY} ${name} ${port}\` (builds the current source as Release into C:/Users/giorg/ertad-tools/tmp/${name}, database ertad_${name}), then \`bash C:/Users/giorg/ertad-tools/tmp/${name}/run.sh reset-demo\`, then start \`bash C:/Users/giorg/ertad-tools/tmp/${name}/run.sh\` as a background task and use http://127.0.0.1:${port}. Run copy.sh again after code changes (stop your copy first). Stop the copy you started before you answer. `

const RULES =
  `Project folder: ${ROOT}. Work only there (temporary files: C:/Users/giorg/ertad-tools/tmp). Never commit, never change ../ge-deal-tracker, never touch the ports 5080, 5174, 5433, never stop, restart or build into what the app on 5090 uses (src/Ertad.Api/bin/Release, web/dist): build .NET in Debug, check the web with \`npx tsc --noEmit\` and \`npx vite build --outDir C:/Users/giorg/ertad-tools/tmp/dist-check\`, never \`npm run build\`. Never stop processes you did not start. Never run scripts/*.ps1. Never contact a real company or payment provider. All demo data is made up. If a permission is denied, do not try another way; say so. Do not start other agents. For a browser use playwright-core from the npx cache (C:/Users/giorg/AppData/Local/npm-cache/_npx/9833c18b2d85bc59/node_modules/playwright-core) with {channel:'chrome', headless:true}; not the shared browser tools. ${FOCUS}\n\n`

const as = (role, goal) =>
  RULES + `Read CLAUDE.md and .claude/agents/${role}.md first: that file is your role. Then docs/BRIEF.md, docs/DECISIONS.md (if it exists), docs/PRODUCT.md, docs/TECHNICAL.md and DESIGN.md as far as you need them, and the skills your role names (.claude/skills/<name>/SKILL.md). Goal: ${goal}\n\n`

const GUARDRAILS =
  'The owner decided (docs/BRIEF.md): online payment with automatic split; members see one all-inclusive price and Ertad\'s earnings are not visible to them; a live reverse auction where the lowest bid wins and is shown; suppliers sign up themselves at once and deliver themselves; Ertad stays a pure self-service middle with no work for the owner except marketing. Changes that improve the business inside these lines (pricing, plans, revenue streams, rules, flows, automation of admin work) may be decided and built. A change that breaks one of these lines is written in docs/DECISIONS.md under "Needs the owner" with the reason and is not built.'

const GAPS = {
  type: 'object',
  required: ['gaps', 'checked'],
  properties: {
    checked: { type: 'string' },
    gaps: {
      type: 'array',
      items: {
        type: 'object',
        required: ['kind', 'title', 'who', 'evidence', 'impact', 'effort', 'proposal'],
        properties: {
          kind: { enum: ['bug', 'product', 'business', 'trust', 'automation', 'technical'] },
          title: { type: 'string' },
          who: { type: 'string' },
          evidence: { type: 'string' },
          impact: { enum: ['high', 'medium', 'low'] },
          effort: { enum: ['S', 'M', 'L'] },
          proposal: { type: 'string' },
        },
      },
    },
  },
}

const FINDINGS = {
  type: 'object',
  required: ['findings', 'checked'],
  properties: {
    checked: { type: 'string' },
    findings: {
      type: 'array',
      items: {
        type: 'object',
        required: ['severity', 'area', 'where', 'problem', 'evidence', 'fix'],
        properties: {
          severity: { enum: ['blocks', 'hurts', 'nice'] },
          area: { enum: ['backend', 'web', 'docs'] },
          where: { type: 'string' },
          problem: { type: 'string' },
          evidence: { type: 'string' },
          fix: { type: 'string' },
        },
      },
    },
  },
}

const TASKS = {
  type: 'object',
  required: ['tasks'],
  properties: {
    tasks: {
      type: 'array',
      items: {
        type: 'object',
        required: ['role', 'label', 'prompt'],
        properties: {
          role: { enum: ['backend-developer', 'frontend-developer'] },
          label: { type: 'string' },
          prompt: { type: 'string' },
        },
      },
    },
  },
}

const VERDICT = {
  type: 'object',
  required: ['allPass', 'results', 'open'],
  properties: { allPass: { type: 'boolean' }, results: { type: 'string' }, open: { type: 'array', items: { type: 'string' } } },
}

// A document is written, then reviewed in parallel and fixed until no reviewer finds anything serious.
async function reviewLoop(phaseName, owner, goal, what, reviewers) {
  let open = []
  for (let round = 1; round <= ROUNDS; round++) {
    const results = await parallel(reviewers.map((r) => () =>
      agent(
        as(r.role, goal) + `Review ${what}, round ${round}. Do not change files. ${r.lens} ` +
          (open.length ? `Reported before, check they are solved or refused with a good reason: ${JSON.stringify(open.map(({ where, problem }) => ({ where, problem })))} Report new things only if they block or hurt. ` : '') +
          'At most 12 findings, the most expensive first, each one checked by you. Blocks: building from it, or acting on it, gives a wrong result. Hurts: clear harm for a household, a supplier, the business or a developer. No matters of taste. An empty list is a good answer when it is true.',
        { label: `${r.name || r.role}: review ${round}`, phase: phaseName, schema: FINDINGS })))
    open = results.filter(Boolean).flatMap((r) => r.findings)
    const serious = open.filter((f) => f.severity !== 'nice')
    log(`${phaseName}, round ${round}: ${serious.length} serious, ${open.length - serious.length} small`)
    if (!open.length) break
    await agent(
      as(owner, goal) + `Reviewers read ${what}. Judge each finding on its merit, then change the documents, also where the same mistake appears elsewhere. Keep them compact: correct and remove, do not pile up. Answer with one line per finding: done, or refused and why.\n${JSON.stringify(open, null, 1)}`,
      { label: `${owner}: fix ${round}`, phase: phaseName })
    if (!serious.length) { open = []; break }
  }
  return open
}

const summary = { cycles: [] }

for (let cycle = 1; cycle <= CYCLES; cycle++) {
  const GOAL = `Version ${VERSION}${CYCLES > 1 ? ` (cycle ${cycle} of ${CYCLES})` : ''}: find what keeps Ertad from winning households and suppliers and from running without the owner, decide, and build it, on top of the current code. ${GUARDRAILS}`

  // 1. Discover: independent lenses, each blind to the others.
  phase('Discover')
  const lenses = [
    { role: 'product-owner', name: 'business', text: 'Business model and money. Use the numbers of PRODUCT.md 5 and 6: does Ertad earn enough per order, per household and per supplier; is commission, Pro and Plus the right mix; which revenue streams fit (for example supplier promotion, a fee per won auction, a membership with more value) without members seeing what Ertad earns; what happens at the start with few suppliers or few households (cold start), with only one bidder, with collusion between suppliers; what keeps households and suppliers from leaving Ertad and dealing directly.' },
    { role: 'ux-designer', name: 'households', text: `Households (skill customer-advocate). ${app('discover-ux', PORTS.discover)}Walk the app as Nino, Keti and a new visitor at 390 px: first visit to first order, paying, waiting, delivery, problems, subscriptions, savings. Where do they hesitate, lose trust, not understand, give up, or not come back? What would make them invite neighbours?` },
    { role: 'product-owner', name: 'suppliers', text: 'Suppliers (skill supplier-negotiation). Walk sign-up to payout as a small farm and as a big distributor: why sign up, why bid low, what they fear (being paid late, unfair problems, a race to the bottom, being suspended), what admin work they need from Ertad today. What would make them prefer Ertad to their own customers?' },
    { role: 'code-reviewer', name: 'trust', text: 'Trust, fraud and abuse: fake households or suppliers, shill bids, a supplier that wins and does not deliver, refund abuse, a household that never pays, data of one household seen by another, money that can be lost between hold, take, payout and refund. Read the code where the rule lives.' },
    { role: 'architect', name: 'automation', text: 'Zero operations: list every piece of work that still needs the admin or the owner (catalogue, shop prices, free-text wishes, cases, suspensions, settings) and how each can be automated safely. Also technical debt that will slow the next versions, and missing tests.' },
    { role: 'qa-tester', name: 'bugs', text: `Bugs. ${app('discover-qa', PORTS['qa-tester'])}Test the acceptance criteria of PRODUCT.md across all roles, then the bad paths, edges of time (deadlines, anti-sniping, days off) and money (rounding, refunds). Also docs/HANDOFF.md "Open".` },
    ...EXTRA_LENSES,
  ]
  const found = await parallel(lenses.map((l) => () =>
    agent(as(l.role, GOAL) + `You look for gaps through one lens. ${l.text} Do not change project files. At most 12 gaps, the most valuable first, each with evidence (a screen, a number, a line of code, a rule). An empty list is a good answer when it is true.`,
      { label: `${l.role}: ${l.name}`, phase: 'Discover', schema: GAPS })))
  const gaps = found.filter(Boolean).flatMap((r, i) => r.gaps.map((g) => ({ lens: lenses[i] && lenses[i].name, ...g })))
  log(`Cycle ${cycle}: ${gaps.length} gaps found${found.some((f) => !f) ? ' (a lens gave no answer)' : ''}`)
  if (!gaps.some((g) => g.impact !== 'low')) { log('Nothing of value left to build'); summary.cycles.push({ cycle, gaps: gaps.length, stopped: 'nothing serious found' }); break }

  // 2. Decide: the product owner chooses, the plan is challenged from three sides.
  phase('Decide')
  await agent(
    as('product-owner', GOAL) + `Here are the gaps the team found. Judge each on its merit and choose the scope of this cycle: at most ${SCOPE} items with the most value for households, suppliers and the business; bugs that hurt always go in. Then:\n1. Write docs/DECISIONS.md (create it if needed, newest cycle on top, keep it short): for each item taken, the decision and why; changes of the business model with the numbers behind them; what was left for later and why; "Needs the owner" for anything that crosses the owner's lines.\n2. Change docs/PRODUCT.md for what was taken: rules, flows, states, acceptance criteria, worked example and demo story (section 13; keep the story short enough for a video under 3 minutes and show the new things in it). Correct and remove, do not pile up. Change docs/BRIEF.md only where a decision changes it inside the owner's lines.\nAnswer with the list taken, left and for the owner.\nGaps:\n${JSON.stringify(gaps, null, 1)}`,
    { label: 'product-owner: decide', phase: 'Decide' })
  const openProduct = await reviewLoop('Decide', 'product-owner', GOAL, 'the changes in docs/DECISIONS.md and docs/PRODUCT.md (git diff shows them)', [
    { role: 'ux-designer', name: 'households', lens: 'As the households of skill customer-advocate on a phone: does the change help them, is anything unclear, are they ever unsure if they are bound or what they pay?' },
    { role: 'code-reviewer', name: 'suppliers and rules', lens: 'As a supplier (skill supplier-negotiation) and as a tester: contradictions, rules with two readings, states without a way out, wrong numbers in the worked example, abuse that the new rules open.' },
    { role: 'architect', name: 'money and effort', lens: 'Money flow (hold, take, payout, refund, commission) stays exact and safe; the decisions are worth what they cost to build; the owner\'s lines are kept.' },
  ])

  // 3. Technical plan and split of the work.
  phase('Technical plan')
  await agent(
    as('architect', GOAL) + 'Change docs/TECHNICAL.md for the changes of docs/PRODUCT.md and docs/DECISIONS.md (git diff shows them): a short chapter on what changes in this version on top, then the contract (TypeScript types, enums, error codes), data model and migration, state transitions, money functions, worker, tests that must exist. Correct and remove, do not pile up.',
    { label: 'architect: change', phase: 'Technical plan' })
  const openTechnical = await reviewLoop('Technical plan', 'architect', GOAL, 'the changes in docs/TECHNICAL.md against docs/PRODUCT.md (git diff shows them)', [
    { role: 'backend-developer', lens: 'Could you build the backend from it without a question? States, money formulas against the worked example, races, worker after days off, migration of existing data.' },
    { role: 'frontend-developer', lens: 'Could you build every changed screen from this contract without an invented field and without calculating money in the browser? No response gives data of another household or of a competing supplier.' },
  ])
  const plan = await agent(
    as('architect', GOAL) + 'Split the building of the changes in docs/TECHNICAL.md into 2 to 4 tasks that developers do at the same time: usually one backend-developer (src/, tests/) and one or two frontend-developer (web/, split by member pages and supplier/admin pages). Each prompt is complete on its own: what to build with section numbers, the files and folders that are only theirs, what shared files they may touch, tests that must exist, the checks that must pass, and that until the backend runs the web works against its own mock in web/dev. Each task answers with what is done, what is open and all changes of the contract.',
    { label: 'architect: split', phase: 'Technical plan', schema: TASKS })

  // 4. Build in parallel, then integrate on an own copy.
  phase('Build')
  const built = await parallel(((plan && plan.tasks) || []).map((t) => () => agent(as(t.role, GOAL) + t.prompt, { label: t.label, phase: 'Build' })))
  await agent(
    as('frontend-developer', GOAL) + `Put the parts together. ${app('join', PORTS.integrate)}Walk the whole story of PRODUCT.md 13 in a browser as every role. Fix every mismatch in web or backend, remove mocks nobody needs, update README.md. All checks must pass: \`dotnet build Ertad.sln\` without warnings and \`dotnet test Ertad.sln\` (Debug), in web/ \`npm run lint\`, \`npm test\` and the tsc and vite build of the rules above. Reports of the developers:\n${built.map((b) => b || '(no report)').join('\n---\n')}`,
    { label: 'frontend-developer: integrate', phase: 'Build' })

  const { clean, previous } = await reviewAndFix(GOAL, `Cycle ${cycle}`)
  summary.cycles.push({ cycle, gaps: gaps.length, openProduct, openTechnical, clean, lastFindings: previous })
}

// Finish mode: args.finish = [{ name, prompt }] built one after another; each item is built and then proven
// in the running app by a tester, and built again with what is missing until it is proven (at most 3 tries).
if (FINISH.length) {
  const GOAL = `Version ${VERSION}: finish what docs/PRODUCT.md, docs/TECHNICAL.md and docs/HANDOFF.md describe as not built yet, completely, so it works in a built app. ${GUARDRAILS}`
  const DONE = {
    type: 'object',
    required: ['done', 'proven', 'missing'],
    properties: { done: { type: 'boolean' }, proven: { type: 'string' }, missing: { type: 'array', items: { type: 'string' } } },
  }
  summary.finish = []
  for (const item of FINISH) {
    phase('Build')
    let missing = []
    let proof = null
    for (let attempt = 1; attempt <= 3; attempt++) {
      const extra = missing.length ? `\nA tester found this still missing or broken after the last try; finish it first:\n${missing.map((m) => '- ' + m).join('\n')}` : ''
      await parallel([
        () => agent(as('backend-developer', GOAL) + `Build the server side of: ${item.name}. ${item.prompt} Follow docs/PRODUCT.md and the contract in docs/TECHNICAL.md; where the contract is missing or wrong, decide the smallest correct form, write it into TECHNICAL.md and tell the web developer's side by writing it in your answer. Endpoints, data, migration if needed, worker steps, demo seed rows for it, tests (with contract fixtures for the web). Do not stop before it is complete: an answer "waiting" or "next step" is not done. All .NET checks pass.${extra}`, { label: `backend: ${item.name} ${attempt}`, phase: 'Build' }),
        () => agent(as('frontend-developer', GOAL) + `Make the web side of: ${item.name} work against the real server. ${item.prompt} Switch its screens on in a build (web/src/lib/v5.ts) as soon as its endpoints exist, follow the contract in docs/TECHNICAL.md (the backend developer builds the server at the same time and may correct the contract there), follow DESIGN.md and the design skills. Tests, lint, tsc and the vite build to the tmp folder pass. Do not stop before it is complete.${extra}`, { label: `web: ${item.name} ${attempt}`, phase: 'Build' }),
      ])
      proof = await agent(
        as('qa-tester', GOAL) + `Prove that this works in a built app, or say what is missing: ${item.name}. ${item.prompt} ${app('verify', 5084)}Run the .NET build and the tests of this feature, then use it in a browser as every role it touches, including one bad path and one way to cheat it. done is true only if everything of it works end to end in the built app; missing lists exactly what does not, with the screen, request or file.`,
        { label: `verify: ${item.name} ${attempt}`, phase: 'Build', schema: DONE })
      missing = (proof && proof.missing) || ['the tester gave no answer']
      log(`${item.name}, try ${attempt}: ${proof && proof.done ? 'proven' : `${missing.length} missing`}`)
      if (proof && proof.done) break
    }
    summary.finish.push({ item: item.name, done: !!(proof && proof.done), missing })
  }
  const { clean, previous } = await reviewAndFix(GOAL, 'Finish')
  summary.cycles.push({ finish: true, clean, lastFindings: previous })
}

// Review and fix until clean.
async function reviewAndFix(GOAL, tag) {
  phase('Review and fix')
  let previous = []
  let clean = false
  for (let round = 1; round <= ROUNDS && !clean; round++) {
    const ask = (role, text) => () =>
      agent(
        as(role, GOAL) + `Round ${round}. ${text} Do not change project files. ` +
          (previous.length ? `Reported before, check that they are really solved: ${JSON.stringify(previous.map(({ where, problem }) => ({ where, problem })))} ` : '') +
          'At most 15 findings, the most expensive first, each verified by you. An empty list is a good answer when it is true.',
        { label: `${role}: round ${round}`, phase: 'Review and fix', schema: FINDINGS })
    const results = await parallel([
      ask('code-reviewer', 'Review the changes (git diff) and the code they touch: correctness of money and states, races, authorization and privacy, worker, tests that cannot fail, needless complexity.'),
      ask('ux-designer', `${app('ux', PORTS['ux-designer'])}Review the running app by screenshots: member screens at 390 and 1440 px, supplier at 390 px, admin at 1440 px, light and dark, the changed screens first. Hierarchy, clarity, text, DESIGN.md, empty and error states, accessibility.`),
      ask('qa-tester', `${app('qa', PORTS['qa-tester'])}Test the acceptance criteria of PRODUCT.md in the browser across all roles, the changed ones first, then the bad paths.`),
    ])
    const missing = results.filter((r) => !r).length
    const all = results.filter(Boolean).flatMap((r) => r.findings)
    const serious = all.filter((f) => f.severity !== 'nice')
    log(`${tag}, round ${round}:${serious.length} serious, ${all.length - serious.length} small${missing ? `, ${missing} reviewer without an answer` : ''}`)
    previous = all
    clean = !serious.length && !missing
    if (!all.length) break
    // A finding goes to the side that is named, and the fixer of each side may change the other side when the cause is there.
    const fix = (role, area, other) => {
      const mine = all.filter((f) => f.area === area || (area === 'web' && f.area === 'docs'))
      return mine.length
        ? agent(as(role, GOAL) + `Fix these findings. They are marked ${area}${area === 'web' ? ' (and docs)' : ''}; another developer fixes the ${other} side at the same time. When the cause is on the other side, change it there in a small step and say so. Check each one first, refuse what is wrong with a reason, find the cause and the same mistake elsewhere, add a test where one can catch it. All checks of your side must pass. Answer with one line per finding.\n${JSON.stringify(mine, null, 1)}`,
          { label: `${role}: fix ${round}`, phase: 'Review and fix' })
        : null
    }
    const fixes = await parallel([async () => fix('backend-developer', 'backend', 'web'), async () => fix('frontend-developer', 'web', 'backend')])
    await agent(
      as('scrum-master', GOAL) + `Round ${round} of fixes is done. Run all checks (dotnet build without warnings and dotnet test in Debug; in web/ npm run lint, npm test, tsc and the vite build to the tmp folder). ${app('close', PORTS['scrum-master'])}Check that it answers and the main pages load without console errors. Repair small things that the two sides broke for each other. Update docs/HANDOFF.md (short: state, what was checked with results, not proven, next steps).\nFindings: ${JSON.stringify(all.map(({ severity, where, problem }) => ({ severity, where, problem })))}\nAnswers: ${fixes.filter(Boolean).join('\n')}`,
      { label: `scrum-master: close ${round}`, phase: 'Review and fix' })
  }
  return { clean, previous }
}

// 6. Final check on a fresh copy.
phase('Final check')
const verdict = await agent(
  as('qa-tester', `Version ${VERSION}: prove that it works.`) + `Final check. Run every check and quote the result lines: \`dotnet build Ertad.sln\` (0 warnings), \`dotnet test Ertad.sln\`, in web/ \`npm run lint\`, \`npm test\`, \`npx tsc --noEmit\` and the vite build to the tmp folder. ${app('final3', 5087)}Walk the whole story of PRODUCT.md 13 by clicks as every role and compare every number with the document. Fix small things yourself (and run the checks again); list what you could not fix.`,
  { label: 'qa-tester: final check', phase: 'Final check', schema: VERDICT })

// 7. Docs to read and understand the whole system.
let openDocs = []
if (DOCS) {
  phase('Docs')
  const goal = `Version ${VERSION}: documents that let a newcomer understand Ertad.`
  const DOC = 'Write in plain English for a reader who knows nothing about Ertad: short sentences, tables, Mermaid diagrams (```mermaid) where a picture explains better. Every fact must match the code and docs/PRODUCT.md as they are now; read the code where you are not sure. No AI mention. Link the other files of docs/guide by their names. ' + DOCS_EXTRA
  await parallel([
    () => agent(as('product-owner', goal) + `${DOC} Write docs/guide/1-product.md (what Ertad is, for whom, the three roles, the journeys of a household and a supplier from first visit to payout, the main rules in words, what is not in it) and docs/guide/2-business.md (business model, where the money comes from and goes with one worked example in numbers and a diagram of the money flow, plans and Plus, why households and suppliers come and stay, competition and risks, the owner's decisions and docs/DECISIONS.md in short, open questions).`, { label: 'product-owner: product and business', phase: 'Docs' }),
    () => agent(as('architect', goal) + `${DOC} Write docs/guide/3-system-design.md (architecture in a diagram, the parts of the backend and web, data model as an ER diagram of the main tables, state machines of group, bid, order, payment and supplier account as diagrams, the worker and the demo clock, security and privacy, the test provider and where a real provider plugs in, how to build, run and test) and docs/guide/4-technical-flows.md (sequence diagrams with short text: sign-up, a wish finding a group, the live auction with anti-sniping, pay and hold, take, delivery code, problem and refund, payout and commission, subscriptions, suspension).`, { label: 'architect: system design and flows', phase: 'Docs' }),
  ])
  await agent(as('scrum-master', goal) + `Write docs/guide/README.md: what each document of docs/guide and docs/ is for and in which order to read them, one screen at most, and a glossary of the words of PRODUCT.md 1. Link it from README.md. ${app('docs', PORTS.docs)}Take a few screenshots of the main screens (member at 390 px, supplier, admin) into docs/guide/img and use them in 1-product.md.`, { label: 'scrum-master: guide index', phase: 'Docs' })
  openDocs = await reviewLoop('Docs', 'architect', goal, 'docs/guide (all files)', [
    { role: 'ux-designer', name: 'newcomer', lens: 'Read it as a new team member or an investor who knows nothing: can you explain the product, the business and how it works after reading? Where do you get lost, what is missing, what is said twice, which diagram does not help or does not render in Mermaid?' },
    { role: 'code-reviewer', name: 'accuracy', lens: 'Check each fact, number, state and flow against the code and docs/PRODUCT.md. Mark wrong things as blocks.' },
  ])
}

// 8. Demo video.
let video = null
// The video is made only when all the work is finished: every finish item proven and the final check passed.
const allFinished = verdict && verdict.allPass && (summary.finish || []).every((f) => f.done)
if (VIDEO && !allFinished) log('No video: not all work is finished (see finish items and the final check)')
if (VIDEO && allFinished) {
  phase('Demo')
  video = await agent(
    as('demo-producer', `Version ${VERSION}: the narrated demo video.`) + `Make the demo video of this version, following the skill demo-video and the story of docs/PRODUCT.md 13. Reuse the tools in C:/Users/giorg/ertad-tools/demo (BRIEF.md is the brief of version 2: write BRIEF_V${VERSION}.md for this one, keep script.json of version 2 as script-v2.json). ${app('video3', PORTS['demo-producer'])}Reset the demo before the final recording. Video: 1920 x 1080, 30 fps, 2 to 3 minutes, same look and voice (Kokoro af_heart, American female) as version 2, a "Made-up data" label, the first line says all data is made up, nothing names a real company, person or address. Save to C:/Users/giorg/Videos/Ertad-demo-v${VERSION}.mp4 (never OneDrive, never overwrite the older videos), index at the front. Extract at least one frame per scene from the final file and look at it: right page, fully loaded, no error, caption equal to the voice; record again until nothing is wrong. Frames into C:/Users/giorg/ertad-tools/demo/checks/v${VERSION}-final. Answer with length, size, scenes with start times, what you checked and anything that does not match.`,
    { label: 'demo-producer: video', phase: 'Demo' })
}

await agent(
  as('scrum-master', `Version ${VERSION}: close.`) + 'Update docs/HANDOFF.md for the end of this work: state, checks with results, what is not proven, decisions that need the owner (from docs/DECISIONS.md), next steps. Short. Answer with the same in at most 15 lines.',
  { label: 'scrum-master: handoff', phase: 'Demo' })

return { ...summary, verdict, openDocs, video }
