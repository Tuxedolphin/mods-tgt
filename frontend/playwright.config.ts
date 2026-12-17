import { defineConfig, devices } from "@playwright/test";

// Separate ports so a run never touches the dev servers on 5173 and 5233
export const API_URL = "http://localhost:5299";
const NUSMODS_URL = "http://localhost:4198";
export const WEB_URL = "http://localhost:4199";

export default defineConfig({
  testDir: "e2e",
  testMatch: "**/*.e2e.ts",
  globalSetup: "./e2e/global-setup.ts",
  fullyParallel: false,
  workers: 1,
  retries: process.env.CI ? 1 : 0,
  reporter: process.env.CI ? [["github"], ["list"]] : "list",
  timeout: 60_000,
  use: {
    baseURL: WEB_URL,
    channel: "chromium",
    trace: "retain-on-failure",
  },
  projects: [
    {
      name: "desktop",
      use: { ...devices["Desktop Chrome"], channel: "chromium" },
      testIgnore: "**/*.phone.e2e.ts",
    },
    {
      name: "phone",
      use: { ...devices["Pixel 7"], channel: "chromium" },
      testMatch: "**/*.phone.e2e.ts",
    },
  ],
  webServer: [
    {
      // The backend reads NUSMods too, so it gets the same saved files as the browser
      command: "node e2e/nusmods-server.mjs 4198",
      url: `${NUSMODS_URL}/CS2100.json`,
      reuseExistingServer: false,
    },
    {
      // A fresh database each run; emails are written to the log instead of sent
      command:
        "rm -rf e2e/.data && mkdir -p e2e/.data && cd ../backend && dotnet run --no-launch-profile > ../frontend/e2e/.data/backend.log 2>&1",
      url: `${API_URL}/health`,
      timeout: 180_000,
      reuseExistingServer: false,
      env: {
        ASPNETCORE_ENVIRONMENT: "Development",
        ASPNETCORE_URLS: API_URL,
        DOTNET_ROLL_FORWARD: "Major",
        App__DataDirectory: `${process.cwd()}/e2e/.data`,
        App__PublicApiUrl: API_URL,
        App__FrontendUrl: WEB_URL,
        Jwt__SigningKey: "e2e-signing-key-0123456789abcdef0123456789",
        Smtp__Host: "",
        NusMods__BaseUrl: `${NUSMODS_URL}/`,
        App__AuthRequestsPerMinute: "1000",
      },
    },
    {
      command: "vite dev --port 4199 --strictPort",
      url: WEB_URL,
      timeout: 120_000,
      reuseExistingServer: false,
      env: {
        PUBLIC_DB_LINK: API_URL,
        PUBLIC_VERSION_NUMBER: "e2e",
        PUBLIC_GITHUB_SHA_VALUE: "e2e",
      },
    },
  ],
});
