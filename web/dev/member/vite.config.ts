import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { fileURLToPath } from 'node:url'
import { defineConfig, type Plugin } from 'vite'
import { handle } from './mock'

// The member pages with the mock backend, while the real one is built:
//   cd web && npx vite --config dev/member/vite.config.ts      then http://127.0.0.1:5191
// Port 5191, so it never meets the app (5090), its Vite (5183) or ge-deal-tracker (5080, 5174).

const mock: Plugin = {
  name: 'member-mock',
  configureServer(server) {
    server.middlewares.use('/api', (req, res) => {
      let text = ''
      req.on('data', (chunk) => (text += chunk))
      req.on('end', () => {
        const answer = handle(req.method ?? 'GET', req.url ?? '/', text ? JSON.parse(text) : {})
        res.statusCode = answer.status
        res.setHeader('Content-Type', answer.type ?? 'application/json')
        res.end(answer.status === 204 ? '' : answer.type ? String(answer.body) : JSON.stringify(answer.body))
      })
    })
  },
}

export default defineConfig({
  root: fileURLToPath(new URL('../..', import.meta.url)),
  plugins: [mock, react(), tailwindcss()],
  server: { host: '127.0.0.1', port: 5191, strictPort: true },
})
