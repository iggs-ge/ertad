export const meta = {
  name: 'plan',
  description: 'Product plan, then technical plan, each with a review and fix loop',
  whenToUse: 'Before building a new version or a large feature of Ertad',
  phases: [
    { title: 'Product plan', detail: 'product owner writes, customers and operator side review, until clean' },
    { title: 'Technical plan', detail: 'architect writes, backend and frontend/security review, until clean' },
  ],
}

const ROOT = (args && args.root) || 'C:/Users/giorg/OneDrive/Desktop/Personal/ertad'
const GOAL = (args && args.goal) || 'Version 1 as described in docs/BRIEF.md'
const MAX_ROUNDS = 3

const FINDINGS = {
  type: 'object',
  required: ['findings'],
  properties: {
    findings: {
      type: 'array',
      items: {
        type: 'object',
        required: ['severity', 'where', 'problem', 'fix'],
        properties: {
          severity: { enum: ['blocks', 'hurts', 'nice'] },
          where: { type: 'string' },
          problem: { type: 'string' },
          fix: { type: 'string' },
        },
      },
    },
  },
}

const as = (role) =>
  `Project folder: ${ROOT}. Work only there. Read CLAUDE.md, docs/BRIEF.md and .claude/agents/${role}.md first: that file is your role. Read the skills it names when they help (project skills are in .claude/skills/<name>/SKILL.md). Goal: ${GOAL}. Never commit, never change ../ge-deal-tracker, never start other agents.\n\n`

async function writeAndReview(phaseName, writer, file, writePrompt, reviewers) {
  phase(phaseName)
  await agent(as(writer) + writePrompt, { label: `${writer}: write` })
  let open = []
  for (let round = 1; round <= MAX_ROUNDS; round++) {
    const results = await parallel(reviewers.map((r) => () =>
      agent(
        as(r.role) + `Review ${file}, round ${round}. Do not change it. ${r.lens} ` +
          (round > 1 ? `These findings were reported before, check that they are solved or refused with a good reason in the document: ${JSON.stringify(open)}. Report new things only if they block or hurt. ` : '') +
          'Report at most 12 findings, the most expensive first. Blocks: building from this text would give a wrong or contradictory product. Hurts: clear harm for a user or a developer. No matters of taste. An empty list is a good answer.',
        { label: `${r.role}: review ${round}`, phase: phaseName, schema: FINDINGS },
      )))
    if (results.some((r) => !r)) log(`${phaseName}, round ${round}: a reviewer gave no answer`)
    open = results.filter(Boolean).flatMap((r) => r.findings)
    const serious = open.filter((f) => f.severity !== 'nice')
    log(`${phaseName}, round ${round}: ${serious.length} serious, ${open.length - serious.length} small`)
    if (!open.length) break
    await agent(
      as(writer) + `Reviewers read ${file}. Judge each finding on its merit, then change the document, also where the same mistake appears elsewhere. Keep it compact: correct and remove, do not pile up. Answer with one line for each finding: done, or refused and why.\n${JSON.stringify(open, null, 1)}`,
      { label: `${writer}: fix ${round}`, phase: phaseName },
    )
    if (!serious.length) { open = []; break }
  }
  return open
}

const product = await writeAndReview('Product plan', 'product-owner', 'docs/PRODUCT.md',
  'Write docs/PRODUCT.md, the complete product document for this goal. Contents: words we use (one name for each thing), the three roles, every screen and flow with acceptance criteria (numbered, like M-3.2), states of wish, group, request, offer, order and subscription with who moves them and when, exact rules of money (fee, delivery, quantity steps, rounding, reference price, savings) with one worked example from wish to collection, deadlines with default lengths, notifications, demo story (the family, the supplier names, the groups in each state), what is not in this version. At most about 500 lines, in tables and short sentences.',
  [
    { role: 'ux-designer', lens: 'Walk all flows as the members and the invited neighbour of the skill customer-advocate, on a phone: gaps, dead ends, too many steps, words nobody knows, a moment when they do not know if they are bound.' },
    { role: 'code-reviewer', lens: 'Read it as operator, as supplier (skill supplier-negotiation) and as a tester: contradictions, rules with two readings, wrong numbers in the worked example, states without a way out, missing rules when quantities change after a price step was promised.' },
  ])

const technical = await writeAndReview('Technical plan', 'architect', 'docs/TECHNICAL.md',
  'Write docs/TECHNICAL.md for docs/PRODUCT.md. One backend developer and two frontend developers (member side; operator and supplier side) will build from it at the same time, so the API contract must be exact: TypeScript types for all requests and responses, enum values, error codes. Also: folder layout, data model with constraints and indexes, state transitions in code terms, money functions, the worker, concurrency, sign-in and supplier links, demo seed, email outbox, security (cookie, CSRF, rate limits on sign-in, local host only), tests that must exist, build and run scripts. Look at ../ge-deal-tracker (src/GeDeals.Api/Program.cs, web/package.json, web/src/components/ui.tsx, scripts/start.ps1) for conventions and package versions to reuse. The tool folder is C:/Users/giorg/ertad-tools (pgdata on port 5434), PostgreSQL binaries and .NET SDK are those of C:/Users/giorg/ge-deal-tools. At most about 900 lines.',
  [
    { role: 'backend-developer', lens: 'Could you build the backend from it without a question? Check the states, money formulas against the worked example, races, worker after days off, schema.' },
    { role: 'frontend-developer', lens: 'Could you build every screen of docs/PRODUCT.md from this contract without an invented field and without calculating money in the browser? Also check authorization and that no response gives data of another household or of a competing supplier.' },
  ])

return { openProduct: product, openTechnical: technical }
