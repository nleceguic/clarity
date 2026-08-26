// frontend/e2e/fixtures/seed.ts
import { readFileSync } from "node:fs";
import path from "node:path";
import { Client } from "pg";

export async function seed(connectionString: string): Promise<void> {
  const client = new Client({ connectionString });
  await client.connect();
  try {
    const sql = readFileSync(path.join(__dirname, "seed.sql"), "utf8");
    await client.query(sql);
  } finally {
    await client.end();
  }
}
