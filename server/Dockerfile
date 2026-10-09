# syntax=docker/dockerfile:1

# ── Build ────────────────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first so the package layer is cached when only source changes.
COPY Directory.Build.props Directory.Packages.props ./
COPY src/Jobnator.Core/Jobnator.Core.csproj src/Jobnator.Core/
COPY src/Jobnator.Infrastructure/Jobnator.Infrastructure.csproj src/Jobnator.Infrastructure/
COPY src/Jobnator.Api/Jobnator.Api.csproj src/Jobnator.Api/
RUN dotnet restore src/Jobnator.Api/Jobnator.Api.csproj

COPY src/ src/
RUN dotnet publish src/Jobnator.Api/Jobnator.Api.csproj -c Release -o /app --no-restore

# ── Runtime ──────────────────────────────────────────────────────────────────
# Plain ASP.NET image (~220 MB). If Phase 1 needs the Playwright fallback, this switches
# to mcr.microsoft.com/playwright/dotnet.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app .

ENV ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_gcServer=0
# Heroku sets $PORT; 5056 is the local default.
EXPOSE 5056
USER $APP_UID
ENTRYPOINT ["dotnet", "Jobnator.Api.dll"]
