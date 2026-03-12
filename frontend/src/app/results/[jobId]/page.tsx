"use client";

import { useState, useEffect, useMemo } from "react";
import { useParams } from "next/navigation";
import {
    getJobResult,
    getDownloadUrl,
    type JobResultResponse,
    type CodeFileInfo,
    type SecurityVulnerability,
    type TransformationExplanation,
    type NuGetMigration,
} from "@/lib/api";
import * as Diff from "diff";
import { CopyButton } from "@/components/CopyButton";
import { MermaidDiagram } from "@/components/MermaidDiagram";

/* ── SVG Icons ── */
const DownloadIcon = () => (
    <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
        <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4" /><polyline points="7 10 12 15 17 10" /><line x1="12" y1="15" x2="12" y2="3" />
    </svg>
);

const ArrowRight = () => (
    <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
        <line x1="5" y1="12" x2="19" y2="12" /><polyline points="12 5 19 12 12 19" />
    </svg>
);

/* ── Diff Component ── */
function DiffView({ oldText, newText }: { oldText: string; newText: string }) {
    const changes = useMemo(() => Diff.diffLines(oldText || "", newText || ""), [oldText, newText]);

    return (
        <pre className="code-block" style={{ borderRadius: "0 0 12px 12px", margin: 0, maxHeight: 500, overflow: "auto", padding: 0 }}>
            {changes.map((part, i) => {
                const bgColor = part.added ? "rgba(5,150,105,0.08)" : part.removed ? "rgba(220,38,38,0.06)" : "transparent";
                const borderLeft = part.added ? "3px solid #059669" : part.removed ? "3px solid #dc2626" : "3px solid transparent";
                const prefix = part.added ? "+" : part.removed ? "-" : " ";
                const color = part.added ? "#059669" : part.removed ? "#dc2626" : "#e4e4ef";

                return (
                    <div key={i} style={{ background: bgColor, borderLeft, padding: "0 12px" }}>
                        {part.value
                            .split("\n")
                            .filter((l, idx, arr) => idx < arr.length - 1 || l)
                            .map((line, j) => (
                                <div key={j} style={{ color, minHeight: "1.6em" }}>
                                    <span style={{ color: "#6b6b85", opacity: 0.6, marginRight: 8, userSelect: "none" }}>{prefix}</span>
                                    {line}
                                </div>
                            ))}
                    </div>
                );
            })}
        </pre>
    );
}

/* ── Helpers ── */
const severityColor = (s: string) =>
    s === "Critical" ? "#dc2626" : s === "High" ? "#ea580c" : s === "Medium" ? "#d97706" : "#059669";
const severityBg = (s: string) =>
    s === "Critical" ? "#fef2f2" : s === "High" ? "#fff7ed" : s === "Medium" ? "#fffbeb" : "#ecfdf5";
const impactColor = (i: string) =>
    i === "High" ? "var(--error)" : i === "Medium" ? "var(--warning)" : "var(--success)";
const categoryIcon = (c: string): string =>
    ({ architecture: "Architecture", async: "Async", di: "DI", security: "Security", data: "Data" }[c] || "Other");

export default function ResultsPage() {
    const params = useParams();
    const jobId = params.jobId as string;

    const [result, setResult] = useState<JobResultResponse | null>(null);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState<string | null>(null);
    const [selectedFile, setSelectedFile] = useState<number>(0);
    const [activeTab, setActiveTab] = useState<"diff" | "analysis" | "security" | "nuget" | "depgraph" | "explain" | "plan" | "tests" | "validation">("diff");

    useEffect(() => {
        if (!jobId) return;
        const fetchResult = async () => {
            try {
                const data = await getJobResult(jobId);
                setResult(data);
            } catch (err) {
                setError(err instanceof Error ? err.message : "Failed to load results");
            } finally {
                setLoading(false);
            }
        };
        fetchResult();
    }, [jobId]);

    if (loading) {
        return (
            <main style={{ maxWidth: 1100, margin: "0 auto", padding: "48px 24px" }}>
                <div className="skeleton skeleton-title" style={{ marginBottom: 24 }} />
                <div className="skeleton" style={{ height: 140, borderRadius: 12, marginBottom: 24 }} />
                <div style={{ display: "flex", gap: 8, marginBottom: 24 }}>
                    {[1, 2, 3, 4].map(i => <div key={i} className="skeleton" style={{ height: 36, width: 80, borderRadius: 20 }} />)}
                </div>
                <div className="skeleton" style={{ height: 400, borderRadius: 12 }} />
            </main>
        );
    }

    if (error || !result) {
        return (
            <main style={{ textAlign: "center", padding: "100px 0" }}>
                <p style={{ color: "var(--error)", fontSize: 15, marginBottom: 20 }}>{error || "No results found"}</p>
                <a href="/upload" className="btn-primary">Try Again</a>
            </main>
        );
    }

    const m = result.metrics;
    const originalFile = result.originalFiles?.[selectedFile];
    const modernFile = result.modernizedFiles?.[selectedFile];
    const locReduction = m && m.originalLinesOfCode > 0
        ? Math.round(((m.modernizedLinesOfCode - m.originalLinesOfCode) / m.originalLinesOfCode) * 100)
        : 0;

    const tabs = [
        { id: "diff" as const, label: "Code Diff", show: true },
        { id: "analysis" as const, label: "Analysis", show: !!result.analysis },
        { id: "security" as const, label: "Security", show: !!result.security },
        { id: "depgraph" as const, label: "Dependencies", show: !!result.dependencyGraph },
        { id: "nuget" as const, label: "NuGet Map", show: (result.nugetMigrations?.length ?? 0) > 0 },
        { id: "explain" as const, label: "Explanations", show: (result.explanations?.length ?? 0) > 0 },
        { id: "plan" as const, label: "Strategy", show: !!result.plan },
        { id: "tests" as const, label: "Tests", show: !!result.tests },
        { id: "validation" as const, label: "Validation", show: !!result.validation },
    ];

    return (
        <main style={{ padding: "48px 0" }}>
            {/* ── Header ──  */}
            <div className="animate-fade-in" style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", marginBottom: 32 }}>
                <div>
                    <div className="section-label">Results</div>
                    <h1 style={{ fontSize: 32, fontWeight: 800, marginBottom: 6, letterSpacing: "-0.03em" }}>
                        Modernization Complete
                    </h1>
                    <p style={{ color: "var(--text-secondary)", fontSize: 14 }}>
                        Job <code style={{ color: "var(--accent)", fontFamily: "var(--font-mono)", fontSize: 13 }}>{jobId}</code> · {result.originalFiles?.length || 0} files processed
                    </p>
                </div>
                <a
                    href={getDownloadUrl(jobId)}
                    className="btn-primary"
                    style={{ fontSize: 14, padding: "10px 24px", flexShrink: 0 }}
                >
                    <DownloadIcon /> Download .zip
                </a>
            </div>

            {/* ── Metrics Dashboard ── */}
            <div style={{
                background: "var(--bg-secondary)",
                border: "1px solid var(--border)",
                borderRadius: "var(--radius-lg)",
                padding: 24,
                marginBottom: 32,
            }}>
                <h2 style={{ fontSize: 14, fontWeight: 700, marginBottom: 16, textTransform: "uppercase", letterSpacing: "0.05em", color: "var(--text-secondary)" }}>
                    Modernization Metrics
                </h2>
                <div className="metrics-grid" style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(130px, 1fr))", gap: 12 }}>
                    {[
                        { val: m?.originalLinesOfCode || 0, label: "Original LOC", color: "var(--text-primary)" },
                        { val: m?.modernizedLinesOfCode || 0, label: "Modern LOC", color: "var(--success)", sub: locReduction !== 0 ? (locReduction > 0 ? `+${locReduction}%` : `${locReduction}%`) : null },
                        { val: m?.asyncMethodsAdded || 0, label: "Async Methods", color: "var(--info)" },
                        { val: m?.legacyApisReplaced || 0, label: "APIs Replaced", color: "var(--warning)" },
                        { val: m?.testCount || 0, label: "Tests Generated", color: "#7c3aed" },
                        { val: m ? `${(m.confidenceScore * 100).toFixed(0)}%` : "—", label: "Confidence", color: result.validation?.isValid ? "var(--success)" : "var(--warning)" },
                    ].map((metric) => (
                        <div
                            key={metric.label}
                            style={{ background: "var(--bg-card)", border: "1px solid var(--border-light)", borderRadius: "var(--radius-sm)", padding: 16, textAlign: "center" }}
                        >
                            <div style={{ fontSize: 22, fontWeight: 800, color: metric.color }}>{metric.val}</div>
                            <div style={{ fontSize: 11, color: "var(--text-secondary)", marginTop: 4, fontWeight: 500 }}>{metric.label}</div>
                            {metric.sub && (
                                <div style={{ fontSize: 10, color: "var(--text-tertiary)", marginTop: 2 }}>{metric.sub}</div>
                            )}
                        </div>
                    ))}
                </div>

                {m && (m.totalClasses > 0 || m.totalMethods > 0) && (
                    <div style={{ display: "flex", gap: 24, marginTop: 16, paddingTop: 16, borderTop: "1px solid var(--border)", fontSize: 13 }}>
                        <span style={{ color: "var(--text-secondary)" }}>
                            <strong style={{ color: "var(--text-primary)" }}>{m.totalClasses}</strong> classes
                        </span>
                        <span style={{ color: "var(--text-secondary)" }}>
                            <strong style={{ color: "var(--text-primary)" }}>{m.totalMethods}</strong> methods
                        </span>
                        <span style={{ color: "var(--text-secondary)" }}>
                            Avg complexity: <strong style={{ color: m.avgComplexity > 5 ? "var(--warning)" : "var(--success)" }}>{m.avgComplexity.toFixed(1)}</strong>
                        </span>
                        <span style={{ color: "var(--text-secondary)" }}>
                            <strong style={{ color: "var(--text-primary)" }}>{m.dependencyInjectionPoints}</strong> DI points
                        </span>
                        {m.generatedFiles.length > 0 && (
                            <span style={{ color: "var(--text-secondary)" }}>
                                <strong style={{ color: "var(--accent)" }}>{m.generatedFiles.length}</strong> files generated
                            </span>
                        )}
                    </div>
                )}
            </div>

            {/* ── Tab Pills ── */}
            <div role="tablist" aria-label="Result sections" onKeyDown={(e) => {
                const visible = tabs.filter(t => t.show);
                const idx = visible.findIndex(t => t.id === activeTab);
                if (e.key === "ArrowRight") { e.preventDefault(); setActiveTab(visible[(idx + 1) % visible.length].id); }
                if (e.key === "ArrowLeft") { e.preventDefault(); setActiveTab(visible[(idx - 1 + visible.length) % visible.length].id); }
            }} style={{ display: "flex", gap: 4, marginBottom: 24, overflowX: "auto", paddingBottom: 4 }}>
                {tabs.filter((t) => t.show).map((tab) => (
                    <button
                        key={tab.id}
                        role="tab"
                        aria-selected={activeTab === tab.id}
                        aria-controls={`tabpanel-${tab.id}`}
                        tabIndex={activeTab === tab.id ? 0 : -1}
                        onClick={() => setActiveTab(tab.id)}
                        className={`tab-pill ${activeTab === tab.id ? "active" : ""}`}
                    >
                        {tab.label}
                    </button>
                ))}
            </div>

            {/* ── TAB: DIFF ── */}
            {activeTab === "diff" && (
                <div id="tabpanel-diff" role="tabpanel" aria-label="Code Diff">
                    {result.originalFiles && result.originalFiles.length > 1 && (
                        <div role="group" aria-label="File selector" style={{ display: "flex", gap: 6, marginBottom: 16, flexWrap: "wrap" }}>
                            {result.originalFiles.map((f: CodeFileInfo, i: number) => (
                                <button
                                    key={i}
                                    aria-pressed={selectedFile === i}
                                    onClick={() => setSelectedFile(i)}
                                    style={{
                                        padding: "6px 14px", fontSize: 13, borderRadius: "var(--radius-sm)", cursor: "pointer",
                                        background: selectedFile === i ? "var(--accent)" : "var(--bg-secondary)",
                                        color: selectedFile === i ? "white" : "var(--text-secondary)",
                                        border: "1px solid var(--border)", fontFamily: "var(--font-mono)",
                                        transition: "all 0.2s ease",
                                    }}
                                >
                                    {f.filePath.split("/").pop()}
                                </button>
                            ))}
                        </div>
                    )}


                    <div style={{ marginBottom: 24 }}>
                        <div style={{
                            display: "flex", justifyContent: "space-between", alignItems: "center",
                            padding: "10px 16px", background: "var(--bg-secondary)",
                            border: "1px solid var(--border)", borderRadius: "var(--radius-md) var(--radius-md) 0 0", borderBottom: "none",
                        }}>
                            <span style={{ fontWeight: 600, fontSize: 13, fontFamily: "var(--font-mono)" }}>
                                {originalFile?.filePath} → {modernFile?.filePath}
                            </span>
                            <div style={{ display: "flex", gap: 12, fontSize: 12 }}>
                                <span style={{ color: "var(--error)", display: "flex", alignItems: "center", gap: 4 }}>
                                    <span style={{ width: 8, height: 8, borderRadius: "50%", background: "var(--error)", display: "inline-block" }} />
                                    Removed
                                </span>
                                <span style={{ color: "var(--success)", display: "flex", alignItems: "center", gap: 4 }}>
                                    <span style={{ width: 8, height: 8, borderRadius: "50%", background: "var(--success)", display: "inline-block" }} />
                                    Added
                                </span>
                            </div>
                        </div>
                        <DiffView oldText={originalFile?.content || ""} newText={modernFile?.content || ""} />
                    </div>

                    <details style={{ marginBottom: 24 }}>
                        <summary style={{ cursor: "pointer", color: "var(--accent)", fontSize: 14, fontWeight: 600, marginBottom: 12 }}>
                            Show side-by-side view
                        </summary>
                        <div className="diff-container">
                            <div className="diff-panel">
                                <div className="diff-header diff-header-old">Original — {originalFile?.filePath}</div>
                                <div className="code-wrapper">
                                    <CopyButton text={originalFile?.content || ""} />
                                    <pre className="code-block" style={{ borderRadius: "0 0 12px 12px", margin: 0, maxHeight: 500, overflow: "auto" }}>
                                        {originalFile?.content || "No file selected"}
                                    </pre>
                                </div>
                            </div>
                            <div className="diff-panel">
                                <div className="diff-header diff-header-new">Modernized (.NET 8) — {modernFile?.filePath}</div>
                                <div className="code-wrapper">
                                    <CopyButton text={modernFile?.content || ""} />
                                    <pre className="code-block" style={{ borderRadius: "0 0 12px 12px", margin: 0, maxHeight: 500, overflow: "auto" }}>
                                        {modernFile?.content || "No file selected"}
                                    </pre>
                                </div>
                            </div>
                        </div>
                    </details>

                    {
                        result.changesApplied && result.changesApplied.length > 0 && (
                            <div className="card" style={{ marginTop: 12 }}>
                                <h3 style={{ fontSize: 14, fontWeight: 700, marginBottom: 12, textTransform: "uppercase", letterSpacing: "0.05em", color: "var(--text-secondary)" }}>Changes Applied</h3>
                                <ul style={{ color: "var(--text-secondary)", fontSize: 13, lineHeight: 1.8, paddingLeft: 20 }}>
                                    {result.changesApplied.map((c: string, i: number) => (
                                        <li key={i}>{c}</li>
                                    ))}
                                </ul>
                            </div>
                        )
                    }
                </div >
            )}

            {/* ── TAB: ANALYSIS ── */}
            {
                activeTab === "analysis" && result.analysis && (
                    <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 16 }}>
                        <div className="card">
                            <h3 style={{ fontSize: 14, fontWeight: 700, marginBottom: 12, textTransform: "uppercase", letterSpacing: "0.05em", color: "var(--text-secondary)" }}>Classes Found</h3>
                            <div style={{ display: "flex", flexWrap: "wrap", gap: 6 }}>
                                {result.analysis.classes.map((c: string) => (
                                    <span key={c} className="badge badge-running" style={{ fontSize: 12 }}>{c}</span>
                                ))}
                            </div>
                        </div>
                        <div className="card">
                            <h3 style={{ fontSize: 14, fontWeight: 700, marginBottom: 12, textTransform: "uppercase", letterSpacing: "0.05em", color: "var(--text-secondary)" }}>Dependencies</h3>
                            <div style={{ display: "flex", flexWrap: "wrap", gap: 6 }}>
                                {result.analysis.dependencies.map((d: string) => (
                                    <span key={d} className="badge badge-pending">{d}</span>
                                ))}
                            </div>
                        </div>
                        <div className="card">
                            <h3 style={{ fontSize: 14, fontWeight: 700, marginBottom: 12, textTransform: "uppercase", letterSpacing: "0.05em", color: "var(--text-secondary)" }}>Patterns</h3>
                            <div style={{ display: "flex", flexWrap: "wrap", gap: 6 }}>
                                {result.analysis.patterns.map((p: string) => (
                                    <span key={p} className="badge badge-completed">{p}</span>
                                ))}
                            </div>
                        </div>
                        <div className="card">
                            <h3 style={{ fontSize: 14, fontWeight: 700, marginBottom: 12, textTransform: "uppercase", letterSpacing: "0.05em", color: "var(--text-secondary)" }}>Summary</h3>
                            <p style={{ color: "var(--text-secondary)", fontSize: 14, lineHeight: 1.6 }}>{result.analysis.summary}</p>
                            <div style={{ marginTop: 12, fontSize: 13, color: "var(--text-tertiary)" }}>
                                {result.analysis.totalFiles} files · {result.analysis.totalLinesOfCode} LOC
                            </div>
                        </div>

                        {result.analysis.totalMethods > 0 && (
                            <div className="card" style={{ gridColumn: "1 / -1" }}>
                                <h3 style={{ fontSize: 14, fontWeight: 700, marginBottom: 16, textTransform: "uppercase", letterSpacing: "0.05em", color: "var(--text-secondary)" }}>Roslyn Deep Analysis</h3>
                                <div style={{ display: "grid", gridTemplateColumns: "repeat(4, 1fr)", gap: 16 }}>
                                    <div style={{ textAlign: "center" }}>
                                        <div style={{ fontSize: 28, fontWeight: 800, color: "var(--info)" }}>{result.analysis.totalMethods}</div>
                                        <div style={{ fontSize: 12, color: "var(--text-secondary)" }}>Total Methods</div>
                                    </div>
                                    <div style={{ textAlign: "center" }}>
                                        <div style={{ fontSize: 28, fontWeight: 800, color: "var(--warning)" }}>{result.analysis.syncMethodCount}</div>
                                        <div style={{ fontSize: 12, color: "var(--text-secondary)" }}>Sync Methods</div>
                                    </div>
                                    <div style={{ textAlign: "center" }}>
                                        <div style={{ fontSize: 28, fontWeight: 800, color: "var(--error)" }}>{result.analysis.legacyApiUsages}</div>
                                        <div style={{ fontSize: 12, color: "var(--text-secondary)" }}>Legacy APIs</div>
                                    </div>
                                    <div style={{ textAlign: "center" }}>
                                        <div style={{ fontSize: 28, fontWeight: 800, color: result.analysis.averageCyclomaticComplexity > 5 ? "var(--warning)" : "var(--success)" }}>
                                            {result.analysis.averageCyclomaticComplexity?.toFixed(1)}
                                        </div>
                                        <div style={{ fontSize: 12, color: "var(--text-secondary)" }}>Avg Complexity</div>
                                    </div>
                                </div>

                                {result.analysis.inheritanceHierarchy?.length > 0 && (
                                    <div style={{ marginTop: 16, paddingTop: 16, borderTop: "1px solid var(--border)" }}>
                                        <div style={{ fontWeight: 600, fontSize: 13, marginBottom: 8, color: "var(--text-secondary)" }}>Inheritance Hierarchy</div>
                                        <div style={{ display: "flex", flexWrap: "wrap", gap: 6 }}>
                                            {result.analysis.inheritanceHierarchy.map((h: string) => (
                                                <span key={h} style={{ fontFamily: "var(--font-mono)", fontSize: 12, color: "var(--accent)", background: "var(--accent-lighter)", padding: "4px 10px", borderRadius: 6 }}>
                                                    {h}
                                                </span>
                                            ))}
                                        </div>
                                    </div>
                                )}

                                {result.analysis.namespacesFound?.length > 0 && (
                                    <div style={{ marginTop: 12 }}>
                                        <div style={{ fontWeight: 600, fontSize: 13, marginBottom: 8, color: "var(--text-secondary)" }}>Namespaces</div>
                                        <div style={{ display: "flex", flexWrap: "wrap", gap: 6 }}>
                                            {result.analysis.namespacesFound.map((n: string) => (
                                                <span key={n} className="badge badge-pending" style={{ fontSize: 11 }}>{n}</span>
                                            ))}
                                        </div>
                                    </div>
                                )}
                            </div>
                        )}
                    </div>
                )
            }

            {/* ── TAB: SECURITY ── */}
            {
                activeTab === "security" && result.security && (
                    <div>
                        <div className="card" style={{ marginBottom: 16, display: "flex", alignItems: "center", gap: 24 }}>
                            <div style={{
                                width: 88, height: 88, borderRadius: "50%",
                                background: `conic-gradient(${result.security.securityScore >= 70 ? "var(--success)" : result.security.securityScore >= 40 ? "var(--warning)" : "var(--error)"} ${result.security.securityScore * 3.6}deg, var(--bg-tertiary) 0deg)`,
                                display: "flex", alignItems: "center", justifyContent: "center", flexShrink: 0,
                            }}>
                                <div style={{ width: 68, height: 68, borderRadius: "50%", background: "var(--bg-card)", display: "flex", flexDirection: "column", alignItems: "center", justifyContent: "center" }}>
                                    <div style={{ fontSize: 22, fontWeight: 800, color: result.security.securityScore >= 70 ? "var(--success)" : result.security.securityScore >= 40 ? "var(--warning)" : "var(--error)" }}>
                                        {result.security.securityScore}
                                    </div>
                                    <div style={{ fontSize: 10, color: "var(--text-tertiary)" }}>/ 100</div>
                                </div>
                            </div>
                            <div style={{ flex: 1 }}>
                                <div style={{ fontWeight: 700, fontSize: 18, marginBottom: 4 }}>Security Score</div>
                                <div style={{ fontSize: 13, color: "var(--text-secondary)", marginBottom: 12 }}>
                                    Risk: <span style={{ fontWeight: 700, color: result.security.overallRiskLevel === "Critical" || result.security.overallRiskLevel === "High" ? "var(--error)" : result.security.overallRiskLevel === "Medium" ? "var(--warning)" : "var(--success)" }}>
                                        {result.security.overallRiskLevel}
                                    </span>
                                </div>
                                <div style={{ display: "flex", gap: 10 }}>
                                    {[
                                        { label: "Critical", count: result.security.criticalCount, color: "#dc2626" },
                                        { label: "High", count: result.security.highCount, color: "#ea580c" },
                                        { label: "Medium", count: result.security.mediumCount, color: "#d97706" },
                                        { label: "Low", count: result.security.lowCount, color: "#059669" },
                                    ].map((s) => (
                                        <div key={s.label} style={{ textAlign: "center", padding: "6px 14px", borderRadius: "var(--radius-sm)", background: `${s.color}08`, border: `1px solid ${s.color}20` }}>
                                            <div style={{ fontSize: 18, fontWeight: 800, color: s.color }}>{s.count}</div>
                                            <div style={{ fontSize: 10, color: "var(--text-secondary)" }}>{s.label}</div>
                                        </div>
                                    ))}
                                </div>
                            </div>
                        </div>

                        {result.security.vulnerabilities.map((v: SecurityVulnerability, i: number) => (
                            <div key={i} className="card" style={{
                                marginBottom: 8, padding: "14px 20px",
                                borderLeft: `3px solid ${severityColor(v.severity)}`,
                            }}>
                                <div style={{ display: "flex", alignItems: "center", gap: 10, marginBottom: 8 }}>
                                    <span style={{
                                        padding: "3px 10px", borderRadius: 6, fontSize: 11, fontWeight: 700,
                                        color: severityColor(v.severity), background: severityBg(v.severity),
                                    }}>{v.severity}</span>
                                    <span style={{ fontWeight: 700, fontSize: 14 }}>{v.title}</span>
                                    {v.cweId && <span style={{ fontSize: 11, color: "var(--text-tertiary)", fontFamily: "var(--font-mono)" }}>{v.cweId}</span>}
                                    <span style={{ fontSize: 11, color: "var(--text-tertiary)", marginLeft: "auto", fontFamily: "var(--font-mono)" }}>
                                        {v.file}{(v.line ?? 0) > 0 ? `:${v.line}` : ""}
                                    </span>
                                </div>
                                <p style={{ color: "var(--text-secondary)", fontSize: 13, marginBottom: 8 }}>{v.description}</p>
                                {v.codeSnippet && (
                                    <pre style={{ background: "var(--bg-tertiary)", padding: 10, borderRadius: "var(--radius-sm)", fontSize: 12, marginBottom: 8, overflow: "auto", border: "1px solid var(--border)" }}>{v.codeSnippet}</pre>
                                )}
                                <div style={{ fontSize: 12, color: "var(--accent)" }}>{v.recommendation}</div>
                            </div>
                        ))}
                    </div>
                )
            }

            {/* ── TAB: DEPENDENCY GRAPH (Mermaid) ── */}
            {
                activeTab === "depgraph" && result.dependencyGraph && (
                    <div className="card">
                        <h3 style={{ fontSize: 14, fontWeight: 700, marginBottom: 8, textTransform: "uppercase", letterSpacing: "0.05em", color: "var(--text-secondary)" }}>Class Dependency Graph</h3>
                        <p style={{ color: "var(--text-secondary)", fontSize: 13, marginBottom: 16 }}>
                            Auto-rendered Mermaid dependency diagram from your codebase analysis.
                        </p>
                        <MermaidDiagram chart={result.dependencyGraph} />
                        <details style={{ marginTop: 16 }}>
                            <summary style={{ cursor: "pointer", color: "var(--accent)", fontSize: 13, fontWeight: 600 }}>Show Mermaid Source</summary>
                            <div className="code-wrapper" style={{ marginTop: 8 }}>
                                <CopyButton text={result.dependencyGraph} />
                                <pre style={{ background: "var(--bg-tertiary)", padding: 16, borderRadius: "var(--radius-sm)", border: "1px solid var(--border)", fontSize: 12, lineHeight: 1.7, whiteSpace: "pre-wrap", margin: 0 }}>{result.dependencyGraph}</pre>
                            </div>
                        </details>
                    </div>
                )
            }

            {/* ── TAB: NUGET ── */}
            {
                activeTab === "nuget" && result.nugetMigrations && result.nugetMigrations.length > 0 && (
                    <div className="card">
                        <h3 style={{ fontSize: 14, fontWeight: 700, marginBottom: 16, textTransform: "uppercase", letterSpacing: "0.05em", color: "var(--text-secondary)" }}>NuGet Package Migration Map</h3>
                        <div style={{ overflowX: "auto" }}>
                            <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 13 }}>
                                <caption style={{ textAlign: "left", fontSize: 12, color: "var(--text-tertiary)", marginBottom: 8, captionSide: "top" as const }}>Legacy NuGet packages and their modern .NET 8 equivalents</caption>
                                <thead>
                                    <tr style={{ borderBottom: "2px solid var(--border)" }}>
                                        <th scope="col" style={{ textAlign: "left", padding: "10px 12px", color: "var(--text-secondary)", fontWeight: 600 }}>Legacy Package</th>
                                        <th scope="col" style={{ textAlign: "center", padding: "10px 4px", color: "var(--text-tertiary)" }}>→</th>
                                        <th scope="col" style={{ textAlign: "left", padding: "10px 12px", color: "var(--text-secondary)", fontWeight: 600 }}>Modern Replacement</th>
                                        <th scope="col" style={{ textAlign: "left", padding: "10px 12px", color: "var(--text-secondary)", fontWeight: 600 }}>Category</th>
                                        <th scope="col" style={{ textAlign: "left", padding: "10px 12px", color: "var(--text-secondary)", fontWeight: 600 }}>Notes</th>
                                    </tr>
                                </thead>
                                <tbody>
                                    {result.nugetMigrations.map((pkg: NuGetMigration, i: number) => (
                                        <tr key={i} style={{ borderBottom: "1px solid var(--border-light)" }}>
                                            <td style={{ padding: "10px 12px", fontFamily: "var(--font-mono)", color: "var(--error)" }}>{pkg.legacyPackage}</td>
                                            <td style={{ textAlign: "center", padding: "10px 4px", color: "var(--text-tertiary)" }}>→</td>
                                            <td style={{ padding: "10px 12px", fontFamily: "var(--font-mono)", color: "var(--success)" }}>{pkg.modernPackage}</td>
                                            <td style={{ padding: "10px 12px" }}>
                                                <span className="badge badge-pending" style={{ fontSize: 11 }}>{pkg.category}</span>
                                            </td>
                                            <td style={{ padding: "10px 12px", color: "var(--text-secondary)", fontSize: 12 }}>{pkg.notes}</td>
                                        </tr>
                                    ))}
                                </tbody>
                            </table>
                        </div>
                    </div>
                )
            }

            {/* ── TAB: EXPLANATIONS ── */}
            {
                activeTab === "explain" && result.explanations && result.explanations.length > 0 && (
                    <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 16 }}>
                        {result.explanations.map((ex: TransformationExplanation, i: number) => (
                            <div key={i} className="card">
                                <div style={{ display: "flex", alignItems: "center", gap: 10, marginBottom: 12 }}>
                                    <div style={{
                                        background: "var(--accent-lighter)", color: "var(--accent)",
                                        padding: "6px 12px", borderRadius: "var(--radius-sm)", fontSize: 12, fontWeight: 600,
                                    }}>
                                        {categoryIcon(ex.category)}
                                    </div>
                                    <div style={{ flex: 1 }}>
                                        <div style={{ fontWeight: 700, fontSize: 15 }}>{ex.title}</div>
                                        <div style={{ display: "flex", gap: 8, marginTop: 4 }}>
                                            <span style={{
                                                padding: "2px 8px", borderRadius: 6, fontSize: 10, fontWeight: 700,
                                                color: impactColor(ex.impact), background: ex.impact === "High" ? "var(--error-bg)" : ex.impact === "Medium" ? "var(--warning-bg)" : "var(--success-bg)",
                                            }}>{ex.impact} impact</span>
                                        </div>
                                    </div>
                                </div>
                                <p style={{ color: "var(--text-secondary)", fontSize: 13, lineHeight: 1.7, margin: 0 }}>{ex.description}</p>
                            </div>
                        ))}
                    </div>
                )
            }

            {/* ── TAB: PLAN ── */}
            {
                activeTab === "plan" && result.plan && (
                    <div>
                        <div className="card" style={{ marginBottom: 16 }}>
                            <h3 style={{ fontSize: 14, fontWeight: 700, marginBottom: 8, textTransform: "uppercase", letterSpacing: "0.05em", color: "var(--text-secondary)" }}>Approach</h3>
                            <p style={{ color: "var(--text-secondary)", fontSize: 14, lineHeight: 1.6 }}>{result.plan.approach}</p>
                            <div style={{ display: "flex", gap: 12, marginTop: 12 }}>
                                <span className={`badge ${result.plan.riskLevel === "Low" ? "badge-completed" : result.plan.riskLevel === "Medium" ? "badge-running" : "badge-failed"}`}>
                                    Risk: {result.plan.riskLevel}
                                </span>
                                <span className="badge badge-pending">~{result.plan.estimatedEffortHours}h effort</span>
                            </div>
                        </div>
                        <div className="card">
                            <h3 style={{ fontSize: 14, fontWeight: 700, marginBottom: 16, textTransform: "uppercase", letterSpacing: "0.05em", color: "var(--text-secondary)" }}>Migration Steps</h3>
                            {result.plan.steps.map((s) => (
                                <div key={s.order} style={{ display: "flex", gap: 12, alignItems: "flex-start", marginBottom: 16, paddingBottom: 16, borderBottom: "1px solid var(--border-light)" }}>
                                    <span className="gradient-text" style={{ fontWeight: 800, fontSize: 18, flexShrink: 0 }}>{s.order}</span>
                                    <div style={{ flex: 1 }}>
                                        <div style={{ fontWeight: 600, marginBottom: 4 }}>{s.name}</div>
                                        <div style={{ color: "var(--text-secondary)", fontSize: 13 }}>{s.description}</div>
                                    </div>
                                    <span className={`badge ${s.priority === "High" ? "badge-failed" : s.priority === "Medium" ? "badge-running" : "badge-pending"}`} style={{ flexShrink: 0 }}>
                                        {s.priority}
                                    </span>
                                </div>
                            ))}
                        </div>
                    </div>
                )
            }

            {/* ── TAB: TESTS ── */}
            {
                activeTab === "tests" && result.tests && (
                    <div>
                        <div className="card" style={{ marginBottom: 16 }}>
                            <p style={{ color: "var(--text-secondary)", fontSize: 14 }}>{result.tests.summary}</p>
                            <div style={{ display: "flex", gap: 8, marginTop: 8 }}>
                                <span className="badge badge-completed">{result.tests.testCount} tests</span>
                                <span className="badge badge-running">{result.tests.framework}</span>
                            </div>
                        </div>
                        {result.tests.testFiles.map((tf: CodeFileInfo, i: number) => (
                            <div key={i} className="card" style={{ marginBottom: 12 }}>
                                <div style={{ fontWeight: 600, marginBottom: 8, fontFamily: "var(--font-mono)", fontSize: 13 }}>{tf.filePath}</div>
                                <pre className="code-block" style={{ maxHeight: 300, overflow: "auto" }}>{tf.content}</pre>
                            </div>
                        ))}
                    </div>
                )
            }

            {/* ── TAB: VALIDATION ── */}
            {
                activeTab === "validation" && result.validation && (
                    <div>
                        <div className="card" style={{ marginBottom: 16, borderColor: result.validation.isValid ? "rgba(5,150,105,0.2)" : "rgba(220,38,38,0.15)" }}>
                            <div style={{ display: "flex", alignItems: "center", gap: 12, marginBottom: 12 }}>
                                <div style={{
                                    width: 44, height: 44, borderRadius: "50%",
                                    background: result.validation.isValid ? "var(--success-bg)" : "var(--warning-bg)",
                                    display: "flex", alignItems: "center", justifyContent: "center",
                                }}>
                                    {result.validation.isValid ? (
                                        <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="var(--success)" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
                                            <polyline points="20 6 9 17 4 12" />
                                        </svg>
                                    ) : (
                                        <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="var(--warning)" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
                                            <path d="M10.29 3.86L1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0z" />
                                            <line x1="12" y1="9" x2="12" y2="13" /><line x1="12" y1="17" x2="12.01" y2="17" />
                                        </svg>
                                    )}
                                </div>
                                <div>
                                    <div style={{ fontWeight: 700, fontSize: 18 }}>
                                        {result.validation.isValid ? "Validation Passed" : "Issues Detected"}
                                    </div>
                                    <div style={{ color: "var(--text-secondary)", fontSize: 14 }}>
                                        Confidence: <strong style={{ color: "var(--accent)" }}>
                                            {(result.validation.confidenceScore * 100).toFixed(0)}%
                                        </strong>
                                    </div>
                                </div>
                            </div>
                            <p style={{ color: "var(--text-secondary)", fontSize: 14 }}>{result.validation.summary}</p>
                        </div>
                        {result.validation.issues.map((issue, i: number) => (
                            <div
                                key={i}
                                className="card"
                                style={{
                                    marginBottom: 8, padding: "12px 20px",
                                    borderLeft: `3px solid ${issue.severity === "Error" ? "var(--error)" : issue.severity === "Warning" ? "var(--warning)" : "var(--info)"}`,
                                }}
                            >
                                <div style={{ display: "flex", alignItems: "center", gap: 8 }}>
                                    <span className={`badge badge-${issue.severity === "Error" ? "failed" : issue.severity === "Warning" ? "running" : "completed"}`}>
                                        {issue.severity}
                                    </span>
                                    <span style={{ fontSize: 13 }}>{issue.message}</span>
                                    <span style={{ fontSize: 12, color: "var(--text-tertiary)", marginLeft: "auto", fontFamily: "var(--font-mono)" }}>
                                        {issue.file}
                                    </span>
                                </div>
                            </div>
                        ))}
                    </div>
                )
            }

            {/* ── Footer Actions ── */}
            <div style={{ display: "flex", gap: 12, marginTop: 40, justifyContent: "center" }}>
                <a href="/upload" className="btn-secondary">
                    <ArrowRight /> Modernize Another
                </a>
                <a
                    href={getDownloadUrl(jobId)}
                    className="btn-primary"
                >
                    <DownloadIcon /> Download Modernized Project
                </a>
            </div>
        </main >
    );
}
