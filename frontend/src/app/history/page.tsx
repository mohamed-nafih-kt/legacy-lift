"use client";

import { useState, useEffect } from "react";
import Link from "next/link";
import { listJobs, type JobSummary } from "@/lib/api";

const statusColors: Record<string, { bg: string; color: string }> = {
    Completed: { bg: "var(--success-bg)", color: "var(--success)" },
    Running: { bg: "var(--info-bg)", color: "var(--info)" },
    Pending: { bg: "var(--bg-tertiary)", color: "var(--text-secondary)" },
    Failed: { bg: "var(--error-bg)", color: "var(--error)" },
};

export default function HistoryPage() {
    const [jobs, setJobs] = useState<JobSummary[]>([]);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState<string | null>(null);

    useEffect(() => {
        listJobs()
            .then((data) => {
                const sorted = [...data].sort(
                    (a, b) => new Date(b.createdAt).getTime() - new Date(a.createdAt).getTime()
                );
                setJobs(sorted);
            })
            .catch((err) => setError(err.message))
            .finally(() => setLoading(false));
    }, []);

    return (
        <main style={{ maxWidth: 900, margin: "0 auto", padding: "48px 0" }}>
            <div className="animate-fade-in">
                <div className="section-label">History</div>
                <h1 style={{ fontSize: 32, fontWeight: 800, marginBottom: 8, letterSpacing: "-0.03em" }}>
                    Modernization Jobs
                </h1>
                <p style={{ color: "var(--text-secondary)", marginBottom: 32, fontSize: 15 }}>
                    All your previous modernization runs in one place.
                </p>
            </div>

            {loading && (
                <div style={{ display: "flex", flexDirection: "column", gap: 12 }}>
                    {[1, 2, 3].map((i) => (
                        <div key={i} className="skeleton skeleton-card" />
                    ))}
                </div>
            )}

            {error && (
                <div style={{
                    background: "var(--error-bg)", border: "1px solid rgba(220,38,38,0.15)",
                    borderRadius: "var(--radius-sm)", padding: "14px 20px",
                    color: "var(--error)", fontSize: 14, fontWeight: 500,
                }}>
                    {error}. Make sure the backend is running on port 5000.
                </div>
            )}

            {!loading && !error && jobs.length === 0 && (
                <div className="card" style={{ textAlign: "center", padding: 48 }}>
                    <svg width="48" height="48" viewBox="0 0 24 24" fill="none" stroke="var(--text-tertiary)" strokeWidth="1.5" style={{ margin: "0 auto 16px" }}>
                        <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4" /><polyline points="17 8 12 3 7 8" /><line x1="12" y1="3" x2="12" y2="15" />
                    </svg>
                    <p style={{ color: "var(--text-secondary)", fontSize: 15, marginBottom: 16 }}>No modernization jobs yet</p>
                    <Link href="/upload" className="btn-primary" style={{ padding: "10px 24px", fontSize: 14 }}>
                        Start Your First Modernization
                    </Link>
                </div>
            )}

            {!loading && jobs.length > 0 && (
                <div style={{ display: "flex", flexDirection: "column", gap: 8 }}>
                    {jobs.map((job) => {
                        const sc = statusColors[job.status] || statusColors.Pending;
                        return (
                            <div key={job.id} className="card" style={{ display: "flex", alignItems: "center", gap: 16, padding: "16px 20px" }}>
                                <div style={{
                                    width: 10, height: 10, borderRadius: "50%",
                                    background: sc.color, flexShrink: 0,
                                }} />
                                <div style={{ flex: 1, minWidth: 0 }}>
                                    <div style={{ display: "flex", alignItems: "center", gap: 10, marginBottom: 4 }}>
                                        <code style={{ fontFamily: "var(--font-mono)", fontSize: 13, color: "var(--accent)" }}>
                                            {job.id.slice(0, 12)}...
                                        </code>
                                        <span style={{
                                            padding: "2px 10px", borderRadius: 6, fontSize: 11, fontWeight: 600,
                                            background: sc.bg, color: sc.color,
                                        }}>
                                            {job.status}
                                        </span>
                                    </div>
                                    <div style={{ fontSize: 12, color: "var(--text-tertiary)" }}>
                                        {new Date(job.createdAt).toLocaleString()} · {job.fileCount} file{job.fileCount !== 1 ? "s" : ""}
                                        {job.currentAgent && job.status === "Running" && (
                                            <span style={{ color: "var(--info)", marginLeft: 8 }}>→ {job.currentAgent}</span>
                                        )}
                                    </div>
                                </div>
                                <div style={{ display: "flex", gap: 8 }}>
                                    {job.status === "Running" && (
                                        <Link href={`/dashboard/${job.id}`} className="btn-secondary" style={{ padding: "6px 16px", fontSize: 12 }}>
                                            Dashboard
                                        </Link>
                                    )}
                                    {job.status === "Completed" && (
                                        <Link href={`/results/${job.id}`} className="btn-primary" style={{ padding: "6px 16px", fontSize: 12 }}>
                                            View Results
                                        </Link>
                                    )}
                                </div>
                            </div>
                        );
                    })}
                </div>
            )}

            <div style={{ marginTop: 32, textAlign: "center" }}>
                <Link href="/upload" className="btn-primary" style={{ padding: "10px 24px", fontSize: 14 }}>
                    Modernize Another Project
                </Link>
            </div>
        </main>
    );
}
