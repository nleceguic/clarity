import type { Metadata } from "next";
import "./globals.css";
import { NavBar } from "@/components/layout/NavBar";
import { AuthGuard } from "@/components/layout/AuthGuard";
import { LocaleProvider } from "@/lib/i18n/LocaleContext";

export const metadata: Metadata = {
  title: "Clarity",
  description: "Decision-quality coaching for League of Legends jungle players.",
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="en">
      <body className="min-h-screen font-sans antialiased">
        <LocaleProvider>
          <NavBar />
          <AuthGuard>
            <main className="mx-auto max-w-5xl px-6 py-8">{children}</main>
          </AuthGuard>
        </LocaleProvider>
      </body>
    </html>
  );
}
