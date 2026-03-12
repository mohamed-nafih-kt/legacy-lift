"use client";

import { useEffect, useRef, useState } from "react";

export function MermaidDiagram({ chart }: { chart: string }) {
    const containerRef = useRef<HTMLDivElement>(null);
    const [error, setError] = useState<string | null>(null);
    const [rendered, setRendered] = useState(false);

    useEffect(() => {
        if (!chart || !containerRef.current) return;

        let cancelled = false;

        async function renderChart() {
            try {
                const mermaid = (await import("mermaid")).default;
                mermaid.initialize({
                    startOnLoad: false,
                    theme: "default",
                    securityLevel: "loose",
                    fontFamily: "'Plus Jakarta Sans', sans-serif",
                });

                if (cancelled) return;

                const id = `mermaid-${Date.now()}`;
                const { svg } = await mermaid.render(id, chart);

                if (!cancelled && containerRef.current) {
                    containerRef.current.innerHTML = svg;
                    setRendered(true);
                }
            } catch (err) {
                if (!cancelled) {
                    setError(err instanceof Error ? err.message : "Failed to render diagram");
                }
            }
        }

        renderChart();
        return () => { cancelled = true; };
    }, [chart]);

    if (error) {
        return (
            <div style={{
                background: "var(--bg-tertiary)", padding: 16, borderRadius: "var(--radius-sm)",
                border: "1px solid var(--border)", fontSize: 13, color: "var(--text-secondary)",
            }}>
                <div style={{ color: "var(--warning)", fontWeight: 600, marginBottom: 8 }}>Could not render diagram</div>
                <pre style={{ margin: 0, whiteSpace: "pre-wrap", fontSize: 12 }}>{chart}</pre>
            </div>
        );
    }

    return (
        <div
            ref={containerRef}
            style={{
                background: "var(--bg-secondary)",
                border: "1px solid var(--border)",
                borderRadius: "var(--radius-sm)",
                padding: 20,
                overflow: "auto",
                minHeight: rendered ? undefined : 100,
                display: "flex",
                alignItems: "center",
                justifyContent: "center",
            }}
        >
            {!rendered && <div className="spinner" style={{ width: 24, height: 24 }} />}
        </div>
    );
}
