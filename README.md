# 🚀 LegacyLift

**From Legacy to Cloud-Native in Hours, Not Months**

LegacyLift is an AI-powered tool that automatically modernizes legacy .NET Framework applications to .NET 8 using 5 specialized AI agents built on Microsoft Semantic Kernel and Azure OpenAI.

## The Problem

Companies waste millions maintaining old .NET Framework applications. Manual modernization takes 18+ months, costs millions, and often fails. Finding developers who understand legacy tech is increasingly impossible.

## The Solution

Upload your legacy .NET Framework code → 5 AI agents analyze, strategize, refactor, test, and validate → Download production-ready .NET 8 code.

### The 5 Agents

| Agent | Role |
|-------|------|
| 🔍 **Discovery Agent** | Scans codebase, maps dependencies, identifies architecture patterns |
| 🧠 **Strategy Agent** | Analyzes complexity, recommends modernization approach |
| ⚡ **Refactor Agent** | Transforms code: Framework→.NET 8, sync→async, old→modern patterns |
| 🧪 **Test Agent** | Generates comprehensive unit and integration tests |
| ✅ **Validation Agent** | Verifies correctness, compares outputs, ensures nothing broke |

## Tech Stack

- **Frontend:** Next.js 14, TypeScript, Tailwind CSS → Vercel
- **Backend:** C# / .NET 8, ASP.NET Core Web API → Azure App Service
- **AI:** Azure OpenAI (GPT-5.0 mini) + Microsoft Semantic Kernel
- **Storage:** Azure Blob Storage
- **Code Analysis:** Roslyn (Microsoft.CodeAnalysis)

## Quick Start

### Prerequisites

- [Node.js 18+](https://nodejs.org/)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Azure OpenAI resource with GPT-5.0 mini deployment

### Setup

```bash
# Clone the repo
git clone https://github.com/YOUR_USERNAME/legacylift.git
cd legacylift

# Frontend
cd frontend
npm install
npm run dev

# Backend (new terminal)
cd backend/LegacyLift.API
dotnet run
```

### Environment Variables

Create `backend/LegacyLift.API/appsettings.Development.json`:

```json
{
  "AzureOpenAI": {
    "Endpoint": "https://YOUR-RESOURCE.openai.azure.com/",
    "ApiKey": "YOUR-API-KEY",
    "DeploymentName": "gpt-5-mini"
  }
}
```

## Project Structure

```
legacylift/
├── frontend/          # Next.js 14 + Tailwind CSS
├── backend/           # .NET 8 solution
│   ├── LegacyLift.API/       # Web API
│   ├── LegacyLift.Agents/    # 5 AI agents
│   ├── LegacyLift.Core/      # Shared models
│   └── LegacyLift.Tests/     # Unit tests
├── samples/           # Demo legacy .NET Framework app
└── docs/              # Architecture diagrams
```

## Architecture

```mermaid
flowchart TB
    subgraph Frontend["Next.js Frontend"]
        Upload["📂 Upload .zip"]
        Dashboard["📊 Live Dashboard"]
        Results["📄 Results + Diff"]
    end

    subgraph API["ASP.NET Core Web API"]
        Controller["ModernizationController"]
        JobStore["In-Memory Job Store"]
    end

    subgraph Pipeline["Agent Orchestrator Pipeline"]
        direction LR
        D["🔍 Discovery Agent"]
        S["🧠 Strategy Agent"]
        R["⚡ Refactor Agent"]
        T["🧪 Test Agent"]
        V["✅ Validation Agent"]
        D -->|AnalysisResult| S
        S -->|ModernizationPlan| R
        R -->|RefactorResult| T
        T -->|TestResult| V
    end

    subgraph AI["Azure OpenAI via Semantic Kernel"]
        GPT5["GPT-5.0 mini"]
        Roslyn["Roslyn Code Analysis"]
    end

    Upload -->|".zip / Demo"| Controller
    Controller -->|"Create Job"| JobStore
    Controller -->|"RunAsync"| Pipeline
    Dashboard -->|"Poll /status"| JobStore
    Results -->|"GET /result"| JobStore
    Results -->|"GET /download"| Controller

    D --> GPT4
    D --> Roslyn
    S --> GPT4
    R --> GPT4
    T --> GPT4
    V --> GPT4

    style Frontend fill:#1a1a2e,stroke:#6c5ce7,color:#e8e8f0
    style API fill:#1a1a2e,stroke:#00cec9,color:#e8e8f0
    style Pipeline fill:#1a1a2e,stroke:#fdcb6e,color:#e8e8f0
    style AI fill:#1a1a2e,stroke:#fd79a8,color:#e8e8f0
```

### Agent Data Flow

```mermaid
sequenceDiagram
    participant U as User
    participant FE as Next.js Frontend
    participant API as ASP.NET Core API
    participant O as Orchestrator
    participant D as Discovery Agent
    participant S as Strategy Agent
    participant R as Refactor Agent
    participant T as Test Agent
    participant V as Validation Agent

    U->>FE: Upload .zip / Click Demo
    FE->>API: POST /api/modernization
    API->>O: RunAsync(job)
    API-->>FE: { jobId }

    loop Poll every 2s
        FE->>API: GET /status/{jobId}
        API-->>FE: { agents[], currentAgent }
    end

    O->>D: ExecuteAsync(files)
    D-->>O: AnalysisResult (classes, deps, patterns)
    O->>S: ExecuteAsync(analysis)
    S-->>O: ModernizationPlan (steps, risks)
    O->>R: ExecuteAsync(plan, files)
    R-->>O: RefactorResult (modernized files)
    O->>T: ExecuteAsync(refactored code)
    T-->>O: TestResult (xUnit test files)
    O->>V: ExecuteAsync(original + refactored + tests)
    V-->>O: ValidationResult (score, issues)

    O-->>API: Job.Status = Completed
    FE->>API: GET /result/{jobId}
    API-->>FE: Full results payload
    FE->>U: Show diff, metrics, download
```

## License

MIT

---

Built for **Microsoft AI Dev Days Hackathon 2026** — Category: *Automate and Optimize Software Delivery (Agentic DevOps)*
