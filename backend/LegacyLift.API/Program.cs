using LegacyLift.Agents;
using LegacyLift.API.Hubs;
using LegacyLift.Core.Models;
using Microsoft.SemanticKernel;

var builder = WebApplication.CreateBuilder(args);

// ── Load .env file if it exists ──
var envPath = Path.Combine(AppContext.BaseDirectory, ".env");
if (!File.Exists(envPath))
    envPath = Path.Combine(Directory.GetCurrentDirectory(), ".env");
if (File.Exists(envPath))
{
    foreach (var line in File.ReadAllLines(envPath))
    {
        var trimmed = line.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith('#')) continue;
        var idx = trimmed.IndexOf('=');
        if (idx <= 0) continue;
        var key = trimmed[..idx].Trim();
        var val = trimmed[(idx + 1)..].Trim();
        Environment.SetEnvironmentVariable(key, val);
    }
    Console.WriteLine("✅ Loaded environment variables from .env file");
}

builder.Configuration.AddEnvironmentVariables();

// ── Add services ──
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "LegacyLift API", Version = "v1" });
});

// ── CORS (allow frontend to call backend, including SignalR WebSockets) ──
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins(
                "http://localhost:3000",              // Next.js dev server
                "http://localhost:3001",             // Alternate port
                "https://*.vercel.app",              // Vercel production
                "https://*.onrender.com",            // Render production
                "https://your-custom-domain.com"     // Custom domain (update as needed)
            )
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();                       // Required for SignalR
    });
});

// ── SignalR for real-time agent streaming ──
builder.Services.AddSignalR();

// ──────────────────────────────────────────────────────────
// AZURE OPENAI CONFIGURATION
// ──────────────────────────────────────────────────────────
// When you have your Azure OpenAI credentials, uncomment
// the Semantic Kernel registration below and the agents
// will use real AI instead of mock responses.
// ──────────────────────────────────────────────────────────

Kernel? semanticKernel = null;

var azureEndpoint = builder.Configuration["AzureOpenAI:Endpoint"];
var azureApiKey = builder.Configuration["AzureOpenAI:ApiKey"];
var azureDeployment = builder.Configuration["AzureOpenAI:DeploymentName"];

if (!string.IsNullOrEmpty(azureEndpoint) && !string.IsNullOrEmpty(azureApiKey))
{
    // ✅ Azure OpenAI is configured — use real AI
    var kernelBuilder = Kernel.CreateBuilder();
    kernelBuilder.AddAzureOpenAIChatCompletion(
        deploymentName: azureDeployment ?? "gpt-5-mini",
        endpoint: azureEndpoint,
        apiKey: azureApiKey
    );
    semanticKernel = kernelBuilder.Build();
    Console.WriteLine("✅ Azure OpenAI configured — agents will use real AI");
}
else
{
    // ⚠️ No Azure OpenAI — agents will use mock responses
    Console.WriteLine("⚠️  Azure OpenAI not configured — using mock AI responses");
    Console.WriteLine("   To enable real AI, add AzureOpenAI settings to appsettings.json:");
    Console.WriteLine("   {");
    Console.WriteLine("     \"AzureOpenAI\": {");
    Console.WriteLine("       \"Endpoint\": \"https://YOUR-RESOURCE.openai.azure.com/\",");
    Console.WriteLine("       \"ApiKey\": \"YOUR-KEY\",");
    Console.WriteLine("       \"DeploymentName\": \"gpt-5-mini\"");
    Console.WriteLine("     }");
    Console.WriteLine("   }");
}

// ── Claude Fallback Configuration ──
var claudeApiKey = builder.Configuration["ClaudeFallback:ApiKey"];
var claudeEnabled = builder.Configuration.GetValue<bool>("ClaudeFallback:Enabled");
var claudeModel = builder.Configuration["ClaudeFallback:Model"] ?? "claude-sonnet-4-20250514";

if (claudeEnabled && !string.IsNullOrEmpty(claudeApiKey))
{
    // Claude fallback is configured — will be used when primary model fails or low confidence
    Console.WriteLine($"✅ Claude fallback configured ({claudeModel}) — will activate on primary failure/low confidence");
}
else
{
    Console.WriteLine("ℹ️  Claude fallback not configured — single model mode");
}

// Register fallback settings for agents to access
builder.Services.AddSingleton(new ModelFallbackSettings
{
    PrimaryModel = azureDeployment ?? "mock",
    FallbackModel = claudeModel,
    FallbackEnabled = claudeEnabled && !string.IsNullOrEmpty(claudeApiKey),
    ConfidenceThreshold = builder.Configuration.GetValue<double>("ClaudeFallback:ConfidenceThreshold", 0.6),
    TimeoutSeconds = builder.Configuration.GetValue<int>("ClaudeFallback:TimeoutSeconds", 30)
});

// ── Register agents (they auto-detect mock vs real AI) ──
// Only register Kernel in DI if it's actually configured (avoids null singleton)
if (semanticKernel != null)
{
    builder.Services.AddSingleton(semanticKernel);
}
builder.Services.AddSingleton<DiscoveryAgent>(sp =>
    new DiscoveryAgent(sp.GetRequiredService<ILogger<DiscoveryAgent>>(), semanticKernel));
builder.Services.AddSingleton<StrategyAgent>(sp =>
    new StrategyAgent(sp.GetRequiredService<ILogger<StrategyAgent>>(), semanticKernel));
builder.Services.AddSingleton<RefactorAgent>(sp =>
    new RefactorAgent(sp.GetRequiredService<ILogger<RefactorAgent>>(), semanticKernel));
builder.Services.AddSingleton<TestAgent>(sp =>
    new TestAgent(sp.GetRequiredService<ILogger<TestAgent>>(), semanticKernel));
builder.Services.AddSingleton<ValidationAgent>(sp =>
    new ValidationAgent(sp.GetRequiredService<ILogger<ValidationAgent>>(), semanticKernel));
builder.Services.AddSingleton<SecurityAgent>(sp =>
    new SecurityAgent(sp.GetRequiredService<ILogger<SecurityAgent>>(), semanticKernel));
builder.Services.AddSingleton<AgentOrchestrator>();

var app = builder.Build();

// ── Middleware ──
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();
app.MapControllers();
app.MapHub<ModernizationHub>("/hubs/modernization");

// ── Startup banner ──
Console.WriteLine();
Console.WriteLine("╔═══════════════════════════════════════╗");
Console.WriteLine("║        🚀 LegacyLift API v1.0        ║");
Console.WriteLine("║  From Legacy to Cloud-Native in Hours ║");
Console.WriteLine("╠═══════════════════════════════════════╣");
Console.WriteLine("║  Swagger: http://localhost:5000/swagger║");
Console.WriteLine("║  API:     http://localhost:5000/api    ║");
Console.WriteLine("╚═══════════════════════════════════════╝");
Console.WriteLine();

app.Run();
