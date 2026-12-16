import type { Metadata } from "next";
import { Inter } from "next/font/google";
import "./globals.css";
import { NavBar } from "@/components/layout/NavBar";
import { AuthGuard } from "@/components/layout/AuthGuard";
import { LocaleProvider } from "@/lib/i18n/LocaleContext";
import { DEFAULT_THEME, THEME_INIT_SCRIPT } from "@/lib/theme-mode";

const inter = Inter({ subsets: ["latin"], variable: "--font-inter", display: "swap" });

export const metadata: Metadata = {
  title: "Clarity",
  description: "Decision-quality coaching for League of Legends jungle players.",
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    // The init script sets data-theme before hydration, so the server value may differ.
    <html lang="en" data-theme={DEFAULT_THEME} className={inter.variable} suppressHydrationWarning>
      <head>
        <script dangerouslySetInnerHTML={{ __html: THEME_INIT_SCRIPT }} />
      </head>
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
