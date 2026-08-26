// frontend/e2e/global-setup.ts
import { seed } from "./fixtures/seed";

export default async function globalSetup() {
  const connectionString =
    process.env.CLARITY_E2E_DATABASE_URL ?? "postgres://clarity:changeme@localhost:5432/clarity";
  await seed(connectionString);
}
