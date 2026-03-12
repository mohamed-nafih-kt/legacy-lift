# ── Build stage ──
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy solution and project files first (better layer caching)
COPY LegacyLift.sln ./
COPY LegacyLift.Core/LegacyLift.Core.csproj LegacyLift.Core/
COPY LegacyLift.Agents/LegacyLift.Agents.csproj LegacyLift.Agents/
COPY LegacyLift.API/LegacyLift.API.csproj LegacyLift.API/
COPY LegacyLift.Tests/LegacyLift.Tests.csproj LegacyLift.Tests/
RUN dotnet restore

# Copy everything and publish
COPY . .
RUN dotnet publish LegacyLift.API/LegacyLift.API.csproj -c Release -o /app/publish

# ── Runtime stage ──
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish .

# Render uses PORT env var
ENV ASPNETCORE_URLS=http://+:${PORT:-10000}
EXPOSE 10000

ENTRYPOINT ["dotnet", "LegacyLift.API.dll"]
