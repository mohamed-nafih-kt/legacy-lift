"use client";

import { useState, useRef } from "react";
import { useRouter } from "next/navigation";
import { startModernization } from "@/lib/api";

/* ── SVG Icons ── */
const UploadIcon = () => (
    <svg width="48" height="48" viewBox="0 0 24 24" fill="none" stroke="var(--accent)" strokeWidth="1.5" strokeLinecap="round" strokeLinejoin="round">
        <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4" />
        <polyline points="17 8 12 3 7 8" />
        <line x1="12" y1="3" x2="12" y2="15" />
    </svg>
);

const PackageIcon = () => (
    <svg width="48" height="48" viewBox="0 0 24 24" fill="none" stroke="var(--accent)" strokeWidth="1.5" strokeLinecap="round" strokeLinejoin="round">
        <path d="M16.5 9.4l-9-5.19M21 16V8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73l7 4a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16z" />
        <polyline points="3.27 6.96 12 12.01 20.73 6.96" />
        <line x1="12" y1="22.08" x2="12" y2="12" />
    </svg>
);

const FileIcon = () => (
    <svg width="48" height="48" viewBox="0 0 24 24" fill="none" stroke="var(--accent)" strokeWidth="1.5" strokeLinecap="round" strokeLinejoin="round">
        <path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z" />
        <polyline points="14 2 14 8 20 8" />
        <line x1="16" y1="13" x2="8" y2="13" />
        <line x1="16" y1="17" x2="8" y2="17" />
    </svg>
);

const InfoIcon = () => (
    <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
        <circle cx="12" cy="12" r="10" /><line x1="12" y1="16" x2="12" y2="12" /><line x1="12" y1="8" x2="12.01" y2="8" />
    </svg>
);

const ACCEPTED_EXTENSIONS = [".zip", ".cs", ".vb", ".config", ".csproj", ".sln"];

function isAcceptedFile(name: string): boolean {
    return ACCEPTED_EXTENSIONS.some((ext) => name.toLowerCase().endsWith(ext));
}

function getFileTypeLabel(name: string): string {
    if (name.endsWith(".zip")) return "ZIP Archive";
    if (name.endsWith(".cs")) return "C# Source File";
    if (name.endsWith(".vb")) return "VB.NET Source File";
    if (name.endsWith(".config")) return "Config File";
    if (name.endsWith(".csproj") || name.endsWith(".sln")) return "Project File";
    return "File";
}

export default function UploadPage() {
    const [file, setFile] = useState<File | null>(null);
    const [isDragging, setIsDragging] = useState(false);
    const [isLoading, setIsLoading] = useState(false);
    const [error, setError] = useState<string | null>(null);
    const fileInputRef = useRef<HTMLInputElement>(null);
    const router = useRouter();

    const handleDrop = (e: React.DragEvent) => {
        e.preventDefault();
        setIsDragging(false);
        const droppedFile = e.dataTransfer.files[0];
        if (droppedFile && isAcceptedFile(droppedFile.name)) {
            setFile(droppedFile);
            setError(null);
        } else {
            setError("Unsupported file type. Upload a .zip, .cs, .vb, .config, .csproj, or .sln file.");
        }
    };

    const handleFileSelect = (e: React.ChangeEvent<HTMLInputElement>) => {
        const selected = e.target.files?.[0];
        if (selected) {
            if (!isAcceptedFile(selected.name)) {
                setError("Unsupported file type. Upload a .zip, .cs, .vb, .config, .csproj, or .sln file.");
                return;
            }
            setFile(selected);
            setError(null);
        }
    };

    const handleUpload = async (useDemo: boolean) => {
        setIsLoading(true);
        setError(null);
        try {
            const result = await startModernization(useDemo ? null : file);
            router.push(`/dashboard/${result.jobId}`);
        } catch (err) {
            setError(err instanceof Error ? err.message : "Upload failed");
            setIsLoading(false);
        }
    };

    return (
        <main style={{ maxWidth: 640, margin: "0 auto", padding: "48px 0" }}>
            <div className="animate-fade-in">
                <div className="section-label">Step 1</div>
                <h1 style={{ fontSize: 32, fontWeight: 800, marginBottom: 8, letterSpacing: "-0.03em" }}>
                    Upload Your Legacy Code
                </h1>
                <p style={{ color: "var(--text-secondary)", marginBottom: 36, fontSize: 16, lineHeight: 1.6 }}>
                    Drop in a .zip file containing your .NET Framework project, a single .cs file, or try our built-in sample to see the pipeline in action.
                </p>
            </div>

            {/* ── Dropzone ── */}
            <div
                className={`dropzone ${isDragging ? "active" : ""}`}
                onDrop={handleDrop}
                onDragOver={(e) => { e.preventDefault(); setIsDragging(true); }}
                onDragLeave={() => setIsDragging(false)}
                onClick={() => fileInputRef.current?.click()}
                style={{ marginBottom: 20 }}
            >
                <input
                    ref={fileInputRef}
                    type="file"
                    accept=".zip,.cs,.vb,.config,.csproj,.sln"
                    onChange={handleFileSelect}
                    style={{ display: "none" }}
                />
                {file ? (
                    <div>
                        {file.name.endsWith(".zip") ? <PackageIcon /> : <FileIcon />}
                        <div style={{ fontSize: 16, fontWeight: 600, marginTop: 12, marginBottom: 4 }}>{file.name}</div>
                        <div style={{ color: "var(--text-secondary)", fontSize: 13 }}>
                            {(file.size / 1024).toFixed(1)} KB · {getFileTypeLabel(file.name)} · Click to change
                        </div>
                    </div>
                ) : (
                    <div>
                        <UploadIcon />
                        <div style={{ fontSize: 16, fontWeight: 600, marginTop: 12, marginBottom: 4 }}>
                            {isDragging ? "Drop it here" : "Drag & drop your file"}
                        </div>
                        <div style={{ color: "var(--text-secondary)", fontSize: 13 }}>
                            .zip, .cs, .vb, .config, .csproj, .sln · Max 50MB
                        </div>
                    </div>
                )}
            </div>

            {/* ── Error ── */}
            {error && (
                <div style={{
                    background: "var(--error-bg)",
                    border: "1px solid rgba(220,38,38,0.15)",
                    borderRadius: "var(--radius-sm)",
                    padding: "12px 16px",
                    marginBottom: 20,
                    color: "var(--error)",
                    fontSize: 14,
                    fontWeight: 500,
                }}>
                    {error}
                </div>
            )}

            {/* ── Actions ── */}
            <div style={{ display: "flex", gap: 12, marginBottom: 36 }}>
                <button
                    className="btn-primary"
                    onClick={() => handleUpload(false)}
                    disabled={!file || isLoading}
                    style={{ flex: 1 }}
                >
                    {isLoading ? (
                        <span style={{ display: "flex", alignItems: "center", justifyContent: "center", gap: 8 }}>
                            <span className="spinner" /> Processing...
                        </span>
                    ) : (
                        "Start Modernization"
                    )}
                </button>
                <button
                    className="btn-secondary"
                    onClick={() => handleUpload(true)}
                    disabled={isLoading}
                    style={{ flex: 1 }}
                >
                    Try Demo Sample
                </button>
            </div>

            {/* ── Info Cards ── */}
            <div style={{ display: "flex", flexDirection: "column", gap: 12 }}>
                <div className="card-flat">
                    <div style={{ display: "flex", alignItems: "center", gap: 8, marginBottom: 12 }}>
                        <InfoIcon />
                        <h3 style={{ fontSize: 15, fontWeight: 700 }}>What happens next?</h3>
                    </div>
                    <ol style={{ color: "var(--text-secondary)", fontSize: 14, lineHeight: 2, paddingLeft: 20, margin: 0 }}>
                        <li><strong style={{ color: "var(--text-primary)" }}>Discovery Agent</strong> scans your code and maps the architecture</li>
                        <li><strong style={{ color: "var(--text-primary)" }}>Security Agent</strong> checks for vulnerabilities</li>
                        <li><strong style={{ color: "var(--text-primary)" }}>Strategy Agent</strong> creates a modernization plan</li>
                        <li><strong style={{ color: "var(--text-primary)" }}>Refactor Agent</strong> transforms your code to .NET 8</li>
                        <li><strong style={{ color: "var(--text-primary)" }}>Test Agent</strong> generates comprehensive tests</li>
                        <li><strong style={{ color: "var(--text-primary)" }}>Validation Agent</strong> verifies everything works</li>
                    </ol>
                </div>

                <div className="card-flat">
                    <div style={{ display: "flex", alignItems: "center", gap: 8, marginBottom: 12 }}>
                        <InfoIcon />
                        <h3 style={{ fontSize: 15, fontWeight: 700 }}>Supported Files</h3>
                    </div>
                    <ul style={{ color: "var(--text-secondary)", fontSize: 14, lineHeight: 2, paddingLeft: 20, margin: 0 }}>
                        <li><strong>.zip</strong> — Full .NET Framework project archive</li>
                        <li><strong>.cs</strong> — Single C# source file</li>
                        <li><strong>.vb</strong> — Single VB.NET source file</li>
                        <li><strong>.config</strong> — Web.config or App.config file</li>
                        <li><strong>.csproj / .sln</strong> — Project or Solution file</li>
                    </ul>
                </div>
            </div>
        </main>
    );
}
