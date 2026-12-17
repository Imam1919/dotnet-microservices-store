import react from '@vitejs/plugin-react';
import { defineConfig } from 'vite';

export default defineConfig({
  plugins: [react()],
  build: { assetsInlineLimit: 0 }, // separate files only, so nginx can forbid inline content
  server: {
    port: 5173,
    // While developing, the page comes from Vite and the API from the gateway in Docker.
    proxy: { '/api': { target: 'http://localhost:5100', ws: true } },
  },
});
