"use client";

import { useState, useEffect, useRef, useCallback } from "react";
import { useParams, useRouter } from "next/navigation";
import { getJobStatus, SIGNALR_URL, type AgentStatusInfo, type AgentLogEntry } from "@/lib/api";
import * as signalR from "@microsoft/signalr";
import { useToast, ToastContainer } from "@/components/Toast";

/* ── Agent SVG Icons ── */
const AgentIcons: Record<string, React.ReactNode> = {
    "Discovery Agent": (
        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
            <circle cx="11" cy="11" r="8" /><path d="m21 21-4.3-4.3" />
        </svg>
    ),
    "Security Agent": (
        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
            <path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z" />
        </svg>
    ),
    "Strategy Agent": (
        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
            <path d="M12 2a4 4 0 0 1 4 4c0 1.1-.4 2-1.1 2.7A5 5 0 0 1 18 13a4 4 0 0 1-2 3.4V20a2 2 0 0 1-2 2h-4a2 2 0 0 1-2-2v-3.6A4 4 0 0 1 6 13a5 5 0 0 1 3.1-4.3A4 4 0 0 1 8 6a4 4 0 0 1 4-4z" />
        </svg>
    ),
    "Refactor Agent": (
        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
            <polygon points="13 2 3 14 12 14 11 22 21 10 12 10 13 2" />
        </svg>
    ),
    "Test Agent": (
        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
            <path d="M9 3h6M10 3v6.2a2 2 0 0 1-.5 1.3L4 17.5A2 2 0 0 0 5.5 21h13a2 2 0 0 0 1.5-3.5l-5.5-7a2 2 0 0 1-.5-1.3V3" />
        </svg>
    ),
    "Validation Agent": (
        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
            <path d="M22 11.08V12a10 10 0 1 1-5.93-9.14" /><polyline points="22 4 12 14.01 9 11.01" />
        </svg>
    ),
};

const agentColors: Record<string, { bg: string; color: string }> = {
    "Discovery Agent": { bg: "#eff6ff", color: "#2563eb" },
    "Security Agent": { bg: "#fef2f2", color: "#dc2626" },
    "Strategy Agent": { bg: "#faf5ff", color: "#7c3aed" },
    "Refactor Agent": { bg: "#fff7ed", color: "#ea580c" },
    "Test Agent": { bg: "#ecfdf5", color: "#059669" },
    "Validation Agent": { bg: "#f0fdf4", color: "#16a34a" },
};

const logTypeColors: Record<string, string> = {
    info: "var(--info)",
    success: "var(--success)",
    warning: "var(--warning)",
    detail: "var(--text-secondary)",
};

export default function DashboardPage() {
    const params = useParams();
    const router = useRouter();
    const jobId = params.jobId as string;

    const [status, setStatus] = useState<string>("Pending");
    const [currentAgent, setCurrentAgent] = useState<string>("");
    const [agents, setAgents] = useState<AgentStatusInfo[]>([]);
    const [logs, setLogs] = useState<AgentLogEntry[]>([]);
    const [error, setError] = useState<string | null>(null);
    const [useSignalR, setUseSignalR] = useState(false);
    const hasRedirected = useRef(false);
    const logEndRef = useRef<HTMLDivElement>(null);
    const connectionRef = useRef<signalR.HubConnection | null>(null);
    const prevAgentRef = useRef<string>("");
    const { toasts, addToast } = useToast();

    // ── SignalR connection ──
    useEffect(() => {
        if (!jobId) return;
        const connection = new signalR.HubConnectionBuilder()
            .withUrl(SIGNALR_URL)
            .withAutomaticReconnect()
            .configureLogging(signalR.LogLevel.Warning)
            .build();

        connectionRef.current = connection;

        connection.on("AgentLog", (entry: AgentLogEntry) => {
            setLogs((prev) => [...prev, entry]);
        });

        connection.on("StatusUpdate", (update: { currentAgent: string; status: string }) => {
            setCurrentAgent(update.currentAgent);
            if (update.status === "JobCompleted" && !hasRedirected.current) {
                hasRedirected.current = true;
                setTimeout(() => router.push(`/results/${jobId}`), 2000);
            }
        });

        connection.start()
            .then(() => { connection.invoke("JoinJob", jobId); setUseSignalR(true); })
            .catch(() => { setUseSignalR(false); });

        return () => { connection.stop(); };
    }, [jobId, router]);

    // ── Polling fallback ──
    const poll = useCallback(async () => {
        if (hasRedirected.current) return;
        try {
            const data = await getJobStatus(jobId);
            setStatus(data.status);
            setCurrentAgent(data.currentAgent);
            setAgents(data.agents);
            setError(data.error);
            if (!useSignalR) setLogs(data.logs || []);
            if (data.status === "Completed" && !hasRedirected.current) {
                hasRedirected.current = true;
                setTimeout(() => router.push(`/results/${jobId}`), 2000);
            }
        } catch (err) {
            setError(err instanceof Error ? err.message : "Failed to fetch status");
        }
    }, [jobId, router, useSignalR]);

    useEffect(() => {
        if (!jobId) return;
        const initialPoll = setTimeout(() => {
            if (!hasRedirected.current) {
                void poll();
            }
        }, 0);
        const interval = setInterval(() => {
            if (!hasRedirected.current) {
                void poll();
            }
        }, 2000);
        return () => {
            clearTimeout(initialPoll);
            clearInterval(interval);
        };
    }, [jobId, poll]);

    useEffect(() => {
        logEndRef.current?.scrollIntoView({ behavior: "smooth" });
    }, [logs]);

    const completedCount = agents.filter((a) => a.state === "Completed").length;
    const overallProgress = agents.length > 0 ? (completedCount / agents.length) * 100 : 0;
    const remainingAgents = agents.length - completedCount;
    const estimatedMinutes = remainingAgents > 0 ? Math.ceil(remainingAgents * 0.4) : 0;

    // Toast notification when agent changes
    useEffect(() => {
        if (currentAgent && currentAgent !== prevAgentRef.current) {
            if (prevAgentRef.current) {
                addToast(`${prevAgentRef.current} completed`, "success");
            }
            addToast(`${currentAgent} started`, "info");
            prevAgentRef.current = currentAgent;
        }
        if (status === "Completed" && prevAgentRef.current) {
            addToast("All agents complete! Redirecting...", "success");
            prevAgentRef.current = "";
        }
    }, [currentAgent, status, addToast]);

    return (
        <main style={{ maxWidth: 960, margin: "0 auto", padding: "48px 0" }}>
            <div className="animate-fade-in">
                <div className="section-label">
                    {status === "Completed" ? "Complete" : "Processing"}
                </div>
                <h1 style={{ fontSize: 32, fontWeight: 800, marginBottom: 8, letterSpacing: "-0.03em" }}>
                    {status === "Completed" ? "Modernization Complete" : "Agents are Working..."}
                </h1>
                <div style={{ display: "flex", alignItems: "center", gap: 12, marginBottom: 24 }}>
                    <p style={{ color: "var(--text-secondary)", fontSize: 14 }}>
                        Job ID: <code style={{ color: "var(--accent)", fontFamily: "var(--font-mono)", fontSize: 13 }}>{jobId}</code>
                    </p>
                    {useSignalR && (
                        <span style={{
                            fontSize: 11, padding: "3px 10px", borderRadius: 12,
                            background: "var(--success-bg)", color: "var(--success)",
                            fontWeight: 600, display: "flex", alignItems: "center", gap: 4,
                        }}>
                            <span style={{ width: 6, height: 6, borderRadius: "50%", background: "var(--success)", display: "inline-block" }} />
                            LIVE
                        </span>
                    )}
                </div>
                {/* Screen reader live region for status updates */}
                <div aria-live="polite" aria-atomic="true" role="status">
                    {currentAgent && status === "Running" && (
                        <p style={{ color: "var(--accent)", marginBottom: 24, fontSize: 14, fontWeight: 500 }}>
                            Currently running: <strong>{currentAgent}</strong>
                            {remainingAgents > 0 && ` — ~${estimatedMinutes} min remaining`}
                        </p>
                    )}
                    {status === "Completed" && (
                        <p style={{ color: "var(--success)", marginBottom: 24, fontSize: 14, fontWeight: 500 }}>
                            All agents finished. Redirecting to results…
                        </p>
                    )}
                </div>
            </div>

            {/* ── Overall Progress ── */}
            <div style={{ marginBottom: 32 }}>
                <div style={{ display: "flex", justifyContent: "space-between", marginBottom: 8, fontSize: 13 }}>
                    <span style={{ color: "var(--text-secondary)", fontWeight: 500 }}>Overall Progress</span>
                    <span style={{ fontWeight: 600 }}>
                        {completedCount}/{agents.length} agents
                        {remainingAgents > 0 && status === "Running" && (
                            <span style={{ color: "var(--text-tertiary)", fontWeight: 400, marginLeft: 8 }}>
                                ~{estimatedMinutes} min remaining
                            </span>
                        )}
                    </span>
                </div>
                <div className="progress-bar" style={{ height: 6 }}>
                    <div className="progress-fill" style={{ width: `${overallProgress}%` }} />
                </div>
            </div>

            <ToastContainer toasts={toasts} />

            <div className="dashboard-grid" style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 24 }}>
                {/* ── Agent Pipeline ── */}
                <div>
                    <h3 style={{ fontSize: 14, fontWeight: 700, marginBottom: 12, textTransform: "uppercase", letterSpacing: "0.05em", color: "var(--text-secondary)" }}>Agent Pipeline</h3>
                    <div style={{ display: "flex", flexDirection: "column", gap: 8 }}>
                        {agents.map((agent) => {
                            const colors = agentColors[agent.name] || { bg: "#f3f4f6", color: "#6b7280" };
                            return (
                                <div
                                    key={agent.name}
                                    className={`card ${agent.state === "Running" ? "animate-pulse-glow" : ""}`}
                                    style={{
                                        display: "flex", alignItems: "center", gap: 12, padding: "12px 16px",
                                        opacity: agent.state === "Pending" ? 0.5 : 1,
                                        transition: "opacity 0.3s ease",
                                    }}
                                >
                                    <div className="agent-icon" style={{ background: colors.bg, color: colors.color, width: 36, height: 36 }}>
                                        {AgentIcons[agent.name] || (
                                            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><circle cx="12" cy="12" r="10" /></svg>
                                        )}
                                    </div>
                                    <div style={{ flex: 1, minWidth: 0 }}>
                                        <div style={{ display: "flex", alignItems: "center", gap: 8, marginBottom: 2 }}>
                                            <span style={{ fontWeight: 600, fontSize: 14 }}>{agent.name}</span>
                                            <span className={`badge badge-${agent.state.toLowerCase()}`} style={{ fontSize: 10, padding: "2px 8px" }}>
                                                {agent.state === "Running" && <span className="spinner" style={{ width: 10, height: 10 }} />}
                                                {agent.state}
                                            </span>
                                        </div>
                                        {agent.state !== "Pending" && (
                                            <div className="progress-bar" style={{ marginTop: 4 }}>
                                                <div className="progress-fill" style={{ width: `${agent.progress}%` }} />
                                            </div>
                                        )}
                                    </div>
                                    {agent.completedAt && agent.startedAt && (
                                        <div style={{ color: "var(--text-tertiary)", fontSize: 11, fontWeight: 500, flexShrink: 0 }}>
                                            {((new Date(agent.completedAt).getTime() - new Date(agent.startedAt).getTime()) / 1000).toFixed(1)}s
                                        </div>
                                    )}
                                </div>
                            );
                        })}
                    </div>
                </div>

                {/* ── Communication Log ── */}
                <div>
                    <div style={{ display: "flex", alignItems: "center", gap: 8, marginBottom: 12 }}>
                        <h3 style={{ fontSize: 14, fontWeight: 700, textTransform: "uppercase", letterSpacing: "0.05em", color: "var(--text-secondary)" }}>
                            Agent Communication Log
                        </h3>
                        {useSignalR && <span style={{ fontSize: 10, fontWeight: 600, color: "var(--success)" }}>● Real-time</span>}
                    </div>
                    <div
                        style={{
                            background: "var(--bg-code)",
                            border: "1px solid #2d2d3f",
                            borderRadius: "var(--radius-md)",
                            padding: 16,
                            maxHeight: 500,
                            overflowY: "auto",
                            fontFamily: "var(--font-mono)",
                            fontSize: 12,
                            lineHeight: 1.8,
                        }}
                    >
                        {logs.length === 0 && (
                            <div style={{ color: "#9090a8", fontStyle: "italic" }}>Waiting for agents to start...</div>
                        )}
                        {logs.map((log, i) => (
                            <div key={i} style={{ display: "flex", gap: 8, marginBottom: 2 }}>
                                <span style={{ color: "#6b6b85", flexShrink: 0 }}>
                                    {new Date(log.timestamp).toLocaleTimeString()}
                                </span>
                                <span style={{ flexShrink: 0, fontWeight: 600, color: "#a29bfe" }}>
                                    [{log.agent.split(" ")[0]}]
                                </span>
                                <span style={{ color: logTypeColors[log.type] || "#e4e4ef" }}>
                                    {log.message}
                                </span>
                            </div>
                        ))}
                        <div ref={logEndRef} />
                    </div>
                </div>
            </div>

            {/* ── Error ── */}
            {error && (
                <div style={{
                    background: "var(--error-bg)",
                    border: "1px solid rgba(220,38,38,0.15)",
                    borderRadius: "var(--radius-sm)",
                    padding: "14px 20px",
                    marginTop: 24,
                    color: "var(--error)",
                    fontSize: 14,
                    fontWeight: 500,
                }}>
                    {error}
                </div>
            )}

            {/* ── Completed CTA ── */}
            {status === "Completed" && (
                <div style={{ textAlign: "center", marginTop: 36 }}>
                    <p style={{ color: "var(--success)", fontSize: 15, marginBottom: 16, fontWeight: 600 }}>
                        All agents completed successfully! Redirecting to results...
                    </p>
                    <a href={`/results/${jobId}`} className="btn-primary">
                        View Results
                        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
                            <line x1="5" y1="12" x2="19" y2="12" /><polyline points="12 5 19 12 12 19" />
                        </svg>
                    </a>
                </div>
            )}
        </main>
    );
}
