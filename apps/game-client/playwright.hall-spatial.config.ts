import { defineConfig } from '@playwright/test';

const port = Number(process.env.HALL_SPATIAL_E2E_PORT ?? 4192);
const origin = `http://127.0.0.1:${port}`;
export default defineConfig({
  testDir: './e2e',
  testMatch: '**/hall-spatial.preview.mjs',
  timeout: 60_000,
  expect: { timeout: 15_000 },
  workers: 1,
  reporter: 'list',
  use: {
    browserName: 'chromium', baseURL: origin, viewport: { width: 1280, height: 800 },
    launchOptions: {
      executablePath: process.env.PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH || undefined,
      args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader'],
    },
  },
  webServer: {
    command: `npm run dev -- --host 127.0.0.1 --port ${port} --strictPort`,
    env: { VITE_HALL_SPATIAL_PREVIEW: '1' },
    url: origin, timeout: 45_000, reuseExistingServer: false,
  },
});
