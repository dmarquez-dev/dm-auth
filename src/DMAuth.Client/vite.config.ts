import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: {
    proxy: {
      '/api': {
        target: 'https://localhost:7259',
        changeOrigin: true,
        secure: false,
      },
      // The trailing slash keeps the client's own /connected-apps route off the proxy.
      '/connect/': {
        target: 'https://localhost:7259',
        changeOrigin: true,
        secure: false,
      },
      '/.well-known': {
        target: 'https://localhost:7259',
        changeOrigin: true,
        secure: false,
      },
    },
  },
})
