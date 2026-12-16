import type { NextConfig } from "next";

// The real API (src/Clarity.Api/Program.cs) sets no CORS headers. Rather than requiring a
// backend change this phase, the browser only ever calls same-origin `/api/v1/*`, which this
// rewrite forwards server-side to the real API — no CORS involved at any point.
const API_ORIGIN = process.env.CLARITY_API_ORIGIN ?? "http://localhost:8080";

const nextConfig: NextConfig = {
  // The default bottom-left corner covers the sidebar's log out button in development.
  devIndicators: { position: "bottom-right" },
  // Files named *.dev.tsx (the /dev/ui review page) are routes only outside production.
  pageExtensions: process.env.NODE_ENV === "production" ? ["tsx", "ts", "jsx", "js"] : ["dev.tsx", "tsx", "ts", "jsx", "js"],
  async redirects() {
    return [
      { source: "/dashboard", destination: "/", permanent: false },
      { source: "/training", destination: "/patterns", permanent: false },
    ];
  },
  async rewrites() {
    return [{ source: "/api/v1/:path*", destination: `${API_ORIGIN}/api/v1/:path*` }];
  },
};

export default nextConfig;
