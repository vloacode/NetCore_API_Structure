import { fileURLToPath, URL } from 'node:url'
import { spawnSync } from 'node:child_process'
import fs from 'node:fs'
import path from 'node:path'
import { env } from 'node:process'

import { defineConfig } from 'vitest/config'
import vue from '@vitejs/plugin-vue'

// Certificado de desarrollo de ASP.NET Core (dotnet dev-certs) para servir Vite por HTTPS, igual que la API.
function devCertificate() {
  const folder = env.APPDATA ? `${env.APPDATA}/ASP.NET/https` : `${env.HOME}/.aspnet/https`
  const cert = path.join(folder, 'kitapi.client.pem')
  const key = path.join(folder, 'kitapi.client.key')
  if (!fs.existsSync(cert) || !fs.existsSync(key)) {
    fs.mkdirSync(folder, { recursive: true })
    const result = spawnSync('dotnet', ['dev-certs', 'https', '--export-path', cert, '--format', 'Pem', '--no-password'], { stdio: 'inherit' })
    if (result.status !== 0) throw new Error('No se pudo exportar el certificado de desarrollo (dotnet dev-certs https).')
  }
  return { cert: fs.readFileSync(cert), key: fs.readFileSync(key) }
}

// La API: la URL que SpaProxy le pasa a Vite al arrancarlo, o la del launchSettings.json.
const apiTarget = env.ASPNETCORE_HTTPS_PORT
  ? `https://localhost:${env.ASPNETCORE_HTTPS_PORT}`
  : env.ASPNETCORE_URLS?.split(';')[0] ?? 'https://localhost:7100'

export default defineConfig(({ command, mode }) => ({
  plugins: [vue()],
  resolve: {
    alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) },
  },
  server: {
    port: 5173,
    strictPort: true,   // debe coincidir con SpaProxyServerUrl del .csproj de la API
    https: command === 'serve' && mode !== 'test' ? devCertificate() : undefined,
    // Mismo origen en desarrollo: solo la API y la salud pasan al backend (sin CORS).
    proxy: {
      '/api': { target: apiTarget, secure: false },
      '/health': { target: apiTarget, secure: false },
    },
  },
  build: {
    sourcemap: false,
    assetsInlineLimit: 0,   // sin data: en CSS/JS: todo sale como archivo (CSP estricta)
  },
  test: {
    environment: 'jsdom',
    include: ['src/**/*.spec.ts'],
  },
}))
