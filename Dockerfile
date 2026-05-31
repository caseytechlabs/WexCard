# ── Build stage ───────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY WexCardApi.sln .
COPY src/WexCardApi/WexCardApi.csproj ./src/WexCardApi/
COPY tests/WexCardApi.Tests/WexCardApi.Tests.csproj ./tests/WexCardApi.Tests/

COPY . .

RUN dotnet restore && dotnet build -c Release --no-restore

# ── Test stage ─────────────────────────────────────────────────────────────
FROM build AS test
WORKDIR /src
RUN dotnet test -c Release --no-build --verbosity normal

# ── Publish stage ──────────────────────────────────────────────────────────
FROM build AS publish
WORKDIR /src/src/WexCardApi
RUN dotnet publish -c Release --no-build -o /app/publish

# ── Runtime stage ──────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

COPY --from=publish /app/publish .

# SQLite DB will be written here; mount a volume in production
VOLUME ["/app/data"]

ENV ASPNETCORE_URLS=http://+:8080
ENV ConnectionStrings__DefaultConnection="Data Source=/app/data/wexcardapi.db"

EXPOSE 8080

ENTRYPOINT ["dotnet", "WexCardApi.dll"]
