/**
 * The version 5 screens whose server part is not built yet (payer abroad, captain, receipt, seasons,
 * forecast, early payout; TECHNICAL.md 0 steps 2 to 4). In a build they are left out, so no page leads to a 404; `npm run dev` shows them.
 * When the server answers all of them (tests/fixtures and contract.test.ts pass), set this to true and delete the flag.
 */
export const v5Live: boolean = import.meta.env.DEV
