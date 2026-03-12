import type { Metadata } from "next";
import Link from "next/link";
import "./globals.css";

export const metadata: Metadata = {
  title: "LegacyLift — AI-Powered .NET Modernization",
  description:
    "Modernize .NET Framework to .NET 8 with 5 specialized AI agents powered by Azure OpenAI and Microsoft Semantic Kernel.",
};

function LogoMark() {
  return (
    <svg width="28" height="28" viewBox="0 0 28 28" fill="none" xmlns="http://www.w3.org/2000/svg">
      <rect width="28" height="28" rx="7" fill="url(#logo-grad)" />
      <path d="M9 19V9l5 4 5-4v10" stroke="#fff" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" />
      <defs>
        <linearGradient id="logo-grad" x1="0" y1="0" x2="28" y2="28">
          <stop stopColor="#4f46e5" />
          <stop offset="1" stopColor="#7c3aed" />
        </linearGradient>
      </defs>
    </svg>
  );
}

export default function RootLayout({
  children,
}: {
  children: React.ReactNode;
}) {
  return (
    <html lang="en">
      <body>
        <div className="container">
          <nav className="navbar">
            <Link href="/" className="navbar-brand">
              <LogoMark />
              <span>LegacyLift</span>
            </Link>
            <div style={{ display: "flex", gap: 8, alignItems: "center" }}>
              <Link
                href="/#how-it-works"
                style={{
                  fontSize: 14,
                  fontWeight: 500,
                  color: "var(--text-secondary)",
                  textDecoration: "none",
                  padding: "8px 16px",
                  borderRadius: "var(--radius-sm)",
                  transition: "color 0.2s",
                }}
              >
                How It Works
              </Link>
              <Link
                href="/history"
                style={{
                  fontSize: 14,
                  fontWeight: 500,
                  color: "var(--text-secondary)",
                  textDecoration: "none",
                  padding: "8px 16px",
                  borderRadius: "var(--radius-sm)",
                  transition: "color 0.2s",
                }}
              >
                History
              </Link>
              <Link
                href="/upload"
                className="btn-primary"
                style={{ padding: "8px 20px", fontSize: 14 }}
              >
                Get Started
              </Link>
            </div>
          </nav>
          {children}
        </div>
      </body>
    </html>
  );
}
