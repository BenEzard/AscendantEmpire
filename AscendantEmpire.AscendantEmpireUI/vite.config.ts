// Import defineConfig from 'vitest/config' (not 'vite') so the `test` block below is typed.
import { defineConfig } from 'vitest/config'
import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'
import path from 'path';

// https://vite.dev/config/
export default defineConfig({
  plugins: [react(), tailwindcss()],
  resolve: {
   alias: {
     "@": path.resolve(import.meta.dirname, "src"),
   },
 },

  // Forces Vite to check timestamps on every request
  server: {
    watch: {
      usePolling: true, // Ensures file edits are always detected
      interval: 100,    // Poll every 100ms (safe default)
    },
  },

  // Optional: disables heavy caching between runs
  optimizeDeps: {
    force: true,
  },

  // Multi-page app: each feature has its own HTML entry so a browser tab only ever loads/mounts one feature. The root index.html is a tiny landing page.
  build: {
    rollupOptions: {
      input: {
        authredirect: path.resolve(import.meta.dirname, "auth-redirect/index.html"),
        landing: path.resolve(import.meta.dirname, "index.html"),
        game: path.resolve(import.meta.dirname, "game/index.html"),
        mapeditor: path.resolve(import.meta.dirname, "mapeditor/index.html"),
        matchmaker: path.resolve(import.meta.dirname, "matchmaker/index.html"),
        system: path.resolve(import.meta.dirname, "system/index.html"),
        entitysetuptool: path.resolve(import.meta.dirname, "entitysetuptool/index.html"),
      },
    },
  },

  test: {
    environment: 'jsdom',
    globals: true,
    setupFiles: './src/test/setup.ts',
    // Node 25+ ships its own localStorage global, which shadows jsdom's and is unusable without a backing file.
    execArgv: ['--no-experimental-webstorage'],
    coverage: {
      provider: 'v8',
      reporter: ['text', 'html'],
    },
  },
});