import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { fileURLToPath } from 'node:url'
import { defineConfig } from 'vite'
import { supplierMock } from './mock'

// The web app with the mock of the supplier and admin API, without a backend:
//   cd web && npx vite --config dev/supplier/vite.config.ts
// Then http://127.0.0.1:5187/api/__as/kartli (supplier) or /api/__as/admin.
export default defineConfig({
  root: fileURLToPath(new URL('../..', import.meta.url)),
  plugins: [supplierMock(), react(), tailwindcss()],
  server: { host: '127.0.0.1', port: 5187, strictPort: true },
})
