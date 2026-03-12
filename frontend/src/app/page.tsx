"use client";

import { useEffect, useRef } from "react";

/* ── SVG Icon Components ── */
const Icons = {
  Search: () => (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
      <circle cx="11" cy="11" r="8" /><path d="m21 21-4.3-4.3" />
    </svg>
  ),
  Brain: () => (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
      <path d="M12 2a4 4 0 0 1 4 4c0 1.1-.4 2-1.1 2.7A5 5 0 0 1 18 13a4 4 0 0 1-2 3.4V20a2 2 0 0 1-2 2h-4a2 2 0 0 1-2-2v-3.6A4 4 0 0 1 6 13a5 5 0 0 1 3.1-4.3A4 4 0 0 1 8 6a4 4 0 0 1 4-4z" />
    </svg>
  ),
  Zap: () => (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
      <polygon points="13 2 3 14 12 14 11 22 21 10 12 10 13 2" />
    </svg>
  ),
  Flask: () => (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
      <path d="M9 3h6M10 3v6.2a2 2 0 0 1-.5 1.3L4 17.5A2 2 0 0 0 5.5 21h13a2 2 0 0 0 1.5-3.5l-5.5-7a2 2 0 0 1-.5-1.3V3" />
    </svg>
  ),
  CheckCircle: () => (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
      <path d="M22 11.08V12a10 10 0 1 1-5.93-9.14" /><polyline points="22 4 12 14.01 9 11.01" />
    </svg>
  ),
  Upload: () => (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
      <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4" /><polyline points="17 8 12 3 7 8" /><line x1="12" y1="3" x2="12" y2="15" />
    </svg>
  ),
  ArrowRight: () => (
    <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
      <line x1="5" y1="12" x2="19" y2="12" /><polyline points="12 5 19 12 12 19" />
    </svg>
  ),
  Code: () => (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
      <polyline points="16 18 22 12 16 6" /><polyline points="8 6 2 12 8 18" />
    </svg>
  ),
  Download: () => (
    <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
      <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4" /><polyline points="7 10 12 15 17 10" /><line x1="12" y1="15" x2="12" y2="3" />
    </svg>
  ),
};

const agentIconColors = [
  { bg: "#eff6ff", color: "#2563eb" },
  { bg: "#faf5ff", color: "#7c3aed" },
  { bg: "#fff7ed", color: "#ea580c" },
  { bg: "#ecfdf5", color: "#059669" },
  { bg: "#f0fdf4", color: "#16a34a" },
];

/* ── Scroll Reveal Hook ── */
function useScrollReveal() {
  const ref = useRef<HTMLDivElement>(null);
  useEffect(() => {
    const el = ref.current;
    if (!el) return;
    const observer = new IntersectionObserver(
      (entries) => {
        entries.forEach((entry) => {
          if (entry.isIntersecting) {
            entry.target.classList.add("visible");
          }
        });
      },
      { threshold: 0.1, rootMargin: "0px 0px -40px 0px" }
    );
    const children = el.querySelectorAll(".reveal");
    children.forEach((child) => observer.observe(child));
    return () => observer.disconnect();
  }, []);
  return ref;
}

export default function HomePage() {
  const scrollRef = useScrollReveal();

  const agents = [
    { icon: <Icons.Search />, name: "Discovery Agent", desc: "Scans codebase, maps dependencies, and identifies architecture patterns and legacy APIs." },
    { icon: <Icons.Brain />, name: "Strategy Agent", desc: "Analyzes complexity and recommends the optimal modernization approach for your project." },
    { icon: <Icons.Zap />, name: "Refactor Agent", desc: "Transforms .NET Framework code to modern .NET 8 patterns with proper async/await." },
    { icon: <Icons.Flask />, name: "Test Agent", desc: "Generates comprehensive unit and integration tests with full code coverage." },
    { icon: <Icons.CheckCircle />, name: "Validation Agent", desc: "Verifies correctness through static analysis and ensures nothing broke." },
  ];

  const steps = [
    { title: "Upload Your Code", desc: "Drop in your legacy .NET Framework project as a .zip file, or try the built-in demo sample." },
    { title: "AI Analysis & Planning", desc: "Five specialized agents scan your codebase, map dependencies, and create a modernization plan." },
    { title: "Automated Refactoring", desc: "Your code is transformed to .NET 8 with modern patterns, dependency injection, and async/await." },
    { title: "Review & Download", desc: "Review side-by-side diffs, security analysis, and download your cloud-native code." },
  ];

  return (
    <main ref={scrollRef}>
      {/* ── Hero Section ── */}
      <section className="hero-bg" style={{ padding: "80px 0 60px", position: "relative" }}>
        <div className="animate-fade-in" style={{ maxWidth: 680 }}>
          <div className="section-label">AI-Powered .NET Modernization</div>
          <h1 className="section-title" style={{ fontSize: 52, marginBottom: 20 }}>
            From Legacy to{" "}
            <span className="gradient-text">Cloud-Native</span>
            <br />
            in Hours, Not Months
          </h1>
          <p className="section-desc" style={{ marginBottom: 40 }}>
            Upload your .NET Framework codebase. Five AI agents powered by Azure OpenAI analyze,
            plan, and modernize it to .NET 8 — automatically.
          </p>
          <div style={{ display: "flex", gap: 12 }}>
            <a href="/upload" className="btn-primary" style={{ fontSize: 16, padding: "14px 32px" }}>
              Start Modernizing <Icons.ArrowRight />
            </a>
            <a href="#how-it-works" className="btn-secondary" style={{ fontSize: 16, padding: "14px 32px" }}>
              See How It Works
            </a>
          </div>
        </div>
      </section>

      {/* ── Stats Bar ── */}
      <section className="reveal" style={{ display: "grid", gridTemplateColumns: "repeat(4, 1fr)", gap: 16, padding: "48px 0", margin: "0 0 20px" }}>
        {[
          { val: "5", label: "AI Agents" },
          { val: ".NET 8", label: "Target Framework" },
          { val: "GPT-5.0 mini", label: "Powered By" },
          { val: "Azure", label: "Cloud-Native" },
        ].map((s, i) => (
          <div key={s.label} className={`stat-card reveal reveal-delay-${i + 1}`}>
            <div style={{ fontSize: 28, fontWeight: 800, color: "var(--accent)", letterSpacing: "-0.02em" }}>{s.val}</div>
            <div style={{ fontSize: 13, color: "var(--text-secondary)", marginTop: 4, fontWeight: 500 }}>{s.label}</div>
          </div>
        ))}
      </section>

      {/* ── Agents Section ── */}
      <section style={{ padding: "40px 0 60px" }}>
        <div className="reveal" style={{ textAlign: "center", marginBottom: 48 }}>
          <div className="section-label">The Pipeline</div>
          <h2 className="section-title" style={{ fontSize: 36 }}>
            5 Specialized AI Agents
          </h2>
          <p style={{ color: "var(--text-secondary)", fontSize: 16, marginTop: 12, maxWidth: 500, margin: "12px auto 0" }}>
            Each agent handles a specific phase of the modernization pipeline, working together to transform your code.
          </p>
        </div>
        <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(210px, 1fr))", gap: 16 }}>
          {agents.map((a, i) => (
            <div key={a.name} className={`card reveal reveal-delay-${i + 1}`}>
              <div
                className="agent-icon"
                style={{ background: agentIconColors[i].bg, color: agentIconColors[i].color, marginBottom: 16 }}
              >
                {a.icon}
              </div>
              <h3 style={{ fontSize: 16, fontWeight: 700, marginBottom: 6, letterSpacing: "-0.01em" }}>{a.name}</h3>
              <p style={{ color: "var(--text-secondary)", fontSize: 14, lineHeight: 1.6 }}>{a.desc}</p>
            </div>
          ))}
        </div>
      </section>

      {/* ── How It Works ── */}
      <section id="how-it-works" style={{ padding: "60px 0", borderTop: "1px solid var(--border)" }}>
        <div className="reveal" style={{ textAlign: "center", marginBottom: 48 }}>
          <div className="section-label">Process</div>
          <h2 className="section-title" style={{ fontSize: 36 }}>How It Works</h2>
        </div>
        <div style={{ maxWidth: 560, margin: "0 auto" }}>
          <div className="step-connector">
            {steps.map((s, i) => (
              <div key={i} className={`step-item reveal reveal-delay-${i + 1}`}>
                <div className="step-number">{i + 1}</div>
                <h3 style={{ fontSize: 18, fontWeight: 700, marginBottom: 4, letterSpacing: "-0.01em" }}>{s.title}</h3>
                <p style={{ color: "var(--text-secondary)", fontSize: 14, lineHeight: 1.7 }}>{s.desc}</p>
              </div>
            ))}
          </div>
        </div>
      </section>

      {/* ── CTA Section ── */}
      <section
        className="reveal"
        style={{
          textAlign: "center",
          padding: "60px 40px",
          margin: "40px 0 60px",
          background: "var(--bg-secondary)",
          borderRadius: "var(--radius-xl)",
          border: "1px solid var(--border)",
        }}
      >
        <h2 style={{ fontSize: 32, fontWeight: 800, marginBottom: 12, letterSpacing: "-0.03em" }}>
          Ready to <span className="gradient-text">Modernize</span>?
        </h2>
        <p style={{ color: "var(--text-secondary)", marginBottom: 28, fontSize: 16, maxWidth: 480, margin: "0 auto 28px" }}>
          Upload your legacy .NET Framework project and let our AI agents handle the heavy lifting.
        </p>
        <a href="/upload" className="btn-primary" style={{ fontSize: 16, padding: "14px 40px" }}>
          Upload Your Code <Icons.ArrowRight />
        </a>
      </section>

      {/* ── Footer ── */}
      <footer style={{
        textAlign: "center",
        padding: "32px 0",
        borderTop: "1px solid var(--border)",
        color: "var(--text-tertiary)",
        fontSize: 13,
      }}>
        <span style={{ fontWeight: 500 }}>LegacyLift</span> · Built with Microsoft Semantic Kernel, Azure OpenAI & .NET 8 · © 2026
      </footer>
    </main>
  );
}
