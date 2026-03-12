const API_BASE = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:5000/api';
export const SIGNALR_URL = process.env.NEXT_PUBLIC_API_URL
    ? process.env.NEXT_PUBLIC_API_URL.replace('/api', '/hubs/modernization')
    : 'http://localhost:5000/hubs/modernization';

export interface AgentStatusInfo {
    name: string;
    state: string;
    message: string;
    progress: number;
    startedAt: string | null;
    completedAt: string | null;
}

export interface AgentLogEntry {
    timestamp: string;
    agent: string;
    message: string;
    type: string; // info, success, warning, detail
}

export interface JobStatusResponse {
    jobId: string;
    status: string;
    currentAgent: string;
    createdAt: string;
    error: string | null;
    agents: AgentStatusInfo[];
    logs: AgentLogEntry[];
}

export interface CodeFileInfo {
    filePath: string;
    content: string;
}

export interface ModernizationMetrics {
    originalLinesOfCode: number;
    modernizedLinesOfCode: number;
    asyncMethodsAdded: number;
    legacyApisReplaced: number;
    dependencyInjectionPoints: number;
    generatedFiles: string[];
    testCount: number;
    confidenceScore: number;
    totalClasses: number;
    totalMethods: number;
    avgComplexity: number;
}

export interface SecurityVulnerability {
    id: string;
    title: string;
    description: string;
    severity: string;     // Critical, High, Medium, Low
    category: string;
    file: string;
    line: number | null;
    codeSnippet: string;
    recommendation: string;
    cweId: string;
}

export interface SecurityResult {
    vulnerabilities: SecurityVulnerability[];
    criticalCount: number;
    highCount: number;
    mediumCount: number;
    lowCount: number;
    overallRiskLevel: string;
    summary: string;
    securityScore: number;
}

export interface TransformationExplanation {
    title: string;
    description: string;
    category: string;    // architecture, async, di, security, data
    impact: string;      // High, Medium, Low
}

export interface NuGetMigration {
    legacyPackage: string;
    modernPackage: string;
    notes: string;
    category: string;
}

export interface JobResultResponse {
    jobId: string;
    status: string;
    originalFiles: CodeFileInfo[];
    analysis: {
        classes: string[];
        dependencies: string[];
        patterns: string[];
        frameworks: string[];
        summary: string;
        totalFiles: number;
        totalLinesOfCode: number;
        totalMethods: number;
        totalProperties: number;
        syncMethodCount: number;
        legacyApiUsages: number;
        averageCyclomaticComplexity: number;
        inheritanceHierarchy: string[];
        namespacesFound: string[];
        dependencyGraph: string;
        nuGetMigrations: NuGetMigration[];
    };
    plan: {
        approach: string;
        riskLevel: string;
        estimatedEffortHours: number;
        steps: { order: number; name: string; description: string; priority: string }[];
        risks: string[];
        recommendations: string[];
    };
    modernizedFiles: CodeFileInfo[];
    changesApplied: string[];
    tests: {
        testFiles: CodeFileInfo[];
        testCount: number;
        framework: string;
        summary: string;
    };
    validation: {
        isValid: boolean;
        confidenceScore: number;
        issues: { severity: string; message: string; file: string; line: number | null }[];
        summary: string;
    };
    security: SecurityResult;
    explanations: TransformationExplanation[];
    dependencyGraph: string;
    nugetMigrations: NuGetMigration[];
    metrics: ModernizationMetrics;
}

/** Start a modernization job. Pass a File for .zip upload, or null for the built-in sample. */
export async function startModernization(file: File | null): Promise<{ jobId: string; filesCount: number }> {
    const formData = new FormData();
    if (file) {
        formData.append('file', file);
    }

    const res = await fetch(`${API_BASE}/modernization`, {
        method: 'POST',
        body: formData,
    });

    if (!res.ok) throw new Error(`Upload failed: ${res.statusText}`);
    return res.json();
}

/** Poll the status of a running job. */
export async function getJobStatus(jobId: string): Promise<JobStatusResponse> {
    const res = await fetch(`${API_BASE}/modernization/${jobId}/status`);
    if (!res.ok) throw new Error(`Status check failed: ${res.statusText}`);
    return res.json();
}

/** Get the full results of a completed job. */
export async function getJobResult(jobId: string): Promise<JobResultResponse> {
    const res = await fetch(`${API_BASE}/modernization/${jobId}/result`);
    if (!res.ok) throw new Error(`Result fetch failed: ${res.statusText}`);
    return res.json();
}

/** Get the download URL for the modernized project .zip */
export function getDownloadUrl(jobId: string): string {
    return `${API_BASE}/modernization/${jobId}/download`;
}

export interface JobSummary {
    id: string;
    status: string;
    currentAgent: string;
    createdAt: string;
    fileCount: number;
}

/** List all jobs for the history page. */
export async function listJobs(): Promise<JobSummary[]> {
    const res = await fetch(`${API_BASE}/modernization`);
    if (!res.ok) throw new Error(`Failed to list jobs: ${res.statusText}`);
    return res.json();
}
