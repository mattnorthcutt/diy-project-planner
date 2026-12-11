import { readFileSync } from 'node:fs'
import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'
import tailwind from '@tailwindcss/vite'

export default defineConfig(() => {
  const certPath = process.env.DIYPLANNER_HTTPS_CERT
  const keyPath = process.env.DIYPLANNER_HTTPS_KEY
  const https = certPath && keyPath ? {
    cert: readFileSync(certPath),
    key: readFileSync(keyPath),
  } : undefined
  return {
    plugins: [react(), tailwind()],
    server: {
      host: 'localhost', port: 5173, strictPort: true, https,
      proxy: {
        '/api': { target: process.env.DIYPLANNER_API_ORIGIN ?? 'https://localhost:7209', secure: true },
      },
    },
  }
})
