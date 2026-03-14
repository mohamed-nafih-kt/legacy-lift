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
// OPENAI CONFIGURATION
// ──────────────────────────────────────────────────────────
// Configure OpenAI API for the agents to use real AI.
// Set OPENAI_API_KEY environment variable.
// ──────────────────────────────────────────────────────────

Kernel? lightKernel = null;
Kernel? heavyKernel = null;

var openaiApiKey = builder.Configuration["OPENAI_API_KEY"];
var lightModel = builder.Configuration["OPENAI_MODEL_LIGHT"] ?? "gpt-3.5-turbo";
var heavyModel = builder.Configuration["OPENAI_MODEL_HEAVY"] ?? "gpt-4";

if (!string.IsNullOrEmpty(openaiApiKey))
{
    // Create light kernel for simple tasks
    var lightBuilder = Kernel.CreateBuilder();
    lightBuilder.AddOpenAIChatCompletion(modelId: lightModel, apiKey: openaiApiKey);
    lightKernel = lightBuilder.Build();

    // Create heavy kernel for complex tasks
    var heavyBuilder = Kernel.CreateBuilder();
    heavyBuilder.AddOpenAIChatCompletion(modelId: heavyModel, apiKey: openaiApiKey);
    heavyKernel = heavyBuilder.Build();

    Console.WriteLine($"✅ OpenAI configured — light model: {lightModel}, heavy model: {heavyModel}");
}
else
{
    // ⚠️ No OpenAI — agents will use mock responses
    Console.WriteLine("⚠️  OpenAI not configured — using mock AI responses");
    Console.WriteLine("   To enable real AI, set the OPENAI_API_KEY environment variable:");
    Console.WriteLine("   export OPENAI_API_KEY=your-api-key-here");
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
    PrimaryModel = heavyModel ?? "mock",
    FallbackModel = claudeModel,
    FallbackEnabled = claudeEnabled && !string.IsNullOrEmpty(claudeApiKey),
    ConfidenceThreshold = builder.Configuration.GetValue<double>("ClaudeFallback:ConfidenceThreshold", 0.6),
    TimeoutSeconds = builder.Configuration.GetValue<int>("ClaudeFallback:TimeoutSeconds", 30)
});

// ── Register agents (they auto-detect mock vs real AI) ──
builder.Services.AddSingleton<DiscoveryAgent>(sp =>
    new DiscoveryAgent(sp.GetRequiredService<ILogger<DiscoveryAgent>>(), lightKernel));
builder.Services.AddSingleton<StrategyAgent>(sp =>
    new StrategyAgent(sp.GetRequiredService<ILogger<StrategyAgent>>(), heavyKernel));
builder.Services.AddSingleton<RefactorAgent>(sp =>
    new RefactorAgent(sp.GetRequiredService<ILogger<RefactorAgent>>(), heavyKernel));
builder.Services.AddSingleton<TestAgent>(sp =>
    new TestAgent(sp.GetRequiredService<ILogger<TestAgent>>(), lightKernel));
builder.Services.AddSingleton<ValidationAgent>(sp =>
    new ValidationAgent(sp.GetRequiredService<ILogger<ValidationAgent>>(), lightKernel));
builder.Services.AddSingleton<SecurityAgent>(sp =>
    new SecurityAgent(sp.GetRequiredService<ILogger<SecurityAgent>>(), lightKernel));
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
