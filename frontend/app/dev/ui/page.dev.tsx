import { Gallery } from "./Gallery";

// The .dev.tsx extension is only a page extension outside production (next.config.ts), so this
// route does not exist in a production build.
export const metadata = { title: "UI primitives · Clarity" };

export default function DevUiPage() {
  return (
    <main className="mx-auto max-w-5xl px-6 py-8">
      <Gallery />
    </main>
  );
}
