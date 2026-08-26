import type { NextConfig } from "next";

// The real API (src/Clarity.Api/Program.cs) sets no CORS headers. Rather than requiring a
// backend change this phase, the browser only ever calls same-origin `/api/v1/*`, which this
// rewrite forwards server-side to the real API — no CORS involved at any point.
const API_ORIGIN = process.env.CLARITY_API_ORIGIN ?? "http://localhost:8080";

const nextConfig: NextConfig = {
  async rewrites() {
    return [{ source: "/api/v1/:path*", destination: `${API_ORIGIN}/api/v1/:path*` }];
  },
};

export default nextConfig;
