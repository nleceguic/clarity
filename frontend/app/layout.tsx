import type { Metadata } from "next";
import "./globals.css";
import { NavBar } from "@/components/layout/NavBar";
import { DevPlayerBanner } from "@/components/layout/DevPlayerBanner";

export const metadata: Metadata = {
  title: "Clarity",
  description: "Decision-quality coaching for League of Legends jungle players.",
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="en">
      <body className="min-h-screen font-sans antialiased">
        <NavBar />
        <DevPlayerBanner />
        <main className="mx-auto max-w-5xl px-6 py-8">{children}</main>
      </body>
    </html>
  );
}
