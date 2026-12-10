# Katalog skills

Ověřené skills z oficiálních repozitářů výrobců. Štítky (`Tag`) vrací `.claude/workflow/scripts/detect-stack.sh`. Skill se doporučí, když projekt má aspoň jeden z jeho štítků. `vždy` znamená každý projekt.

Nový řádek přidávej jen pro repo výrobce dané technologie a jen s názvem skillu, který v repu opravdu existuje (`npx skills add <repo> --list`).

| Tag | Repo | Skill | Proč |
|---|---|---|---|
| vždy | `vercel-labs/skills` | `find-skills` | Dohledá skill k technologii, kterou katalog nezná. |
| vždy | `anthropics/skills` | `skill-creator` | Tvorba vlastních skills projektu. |
| vždy | `anthropics/skills` | `webapp-testing` | Testování webových aplikací přes Playwright. |
| vždy | `anthropics/skills` | `mcp-builder` | Stavba MCP serverů. |
| role:frontend | `anthropics/skills` | `frontend-design` | Výrazný, ne šablonovitý design UI. |
| role:frontend | `vercel-labs/agent-skills` | `web-design-guidelines` | Kontrola UI podle pravidel přístupnosti a UX. |
| react | `vercel-labs/agent-skills` | `react-best-practices` | Výkon a vzory v Reactu a Next.js. |
| react | `vercel-labs/agent-skills` | `composition-patterns` | Skládání komponent bez prop drillingu. |
| react-native | `vercel-labs/agent-skills` | `react-native-skills` | Vzory a výkon v React Native. |
| expo | `expo/skills` | `expo-overview` | Základ práce s Expo. |
| expo | `expo/skills` | `expo-router` | Navigace v Expo Routeru. |
| vercel | `vercel-labs/agent-skills` | `deploy-to-vercel` | Nasazení na Vercel. |
| supabase | `supabase/agent-skills` | `supabase` | Práce se Supabase (auth, RLS, edge functions). |
| supabase, postgres | `supabase/agent-skills` | `supabase-postgres-best-practices` | Schéma, indexy a dotazy v Postgresu. |
| prisma | `prisma/skills` | `prisma-client-api` | Dotazy přes Prisma Client. |
| prisma | `prisma/skills` | `prisma-cli` | Migrace a příkazy Prisma CLI. |
| cloudflare | `cloudflare/skills` | `cloudflare` | Přehled platformy Cloudflare. |
| cloudflare | `cloudflare/skills` | `workers-best-practices` | Vzory pro Workers. |
| cloudflare | `cloudflare/skills` | `wrangler` | Práce s Wrangler CLI. |
| stripe | `stripe/ai` | `stripe-best-practices` | Integrace plateb Stripe. Repo má víc kopií pro různé agenty, vyber tu pro Claude. |
| better-auth | `better-auth/skills` | `best-practices` | Autentizace přes Better Auth. |
| gsap | `greensock/gsap-skills` | `gsap-core` | Animace GSAP. |
| gsap | `greensock/gsap-skills` | `gsap-scrolltrigger` | Animace při scrollování. |
| gsap + react | `greensock/gsap-skills` | `gsap-react` | GSAP v Reactu. |
| playwright | `microsoft/playwright-cli` | `playwright-cli` | Ovládání prohlížeče přes Playwright CLI. |
| claude-api | `anthropics/skills` | `claude-api` | Claude API a Anthropic SDK. |

Pro technologie bez řádku (Go, Rust, .NET, Java, Python frameworky, Vue, Svelte…) hledej přes `find-skills` (`npx skills find <technologie>`) a doporuč jen výsledky z repa výrobce.