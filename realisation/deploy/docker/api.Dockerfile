# Contexte : racine du depot (docker build -f realisation/deploy/docker/api.Dockerfile .).
FROM mcr.microsoft.com/dotnet/sdk:10.0.405-noble AS build
WORKDIR /src
COPY realisation/src/backend/ backend/
COPY realisation/deploy/docker/healthcheck/ healthcheck/
RUN dotnet publish backend/src/Pnmt.Api/Pnmt.Api.csproj -c Release -o /out/app -p:UseAppHost=false
RUN dotnet publish healthcheck/HealthCheck.csproj -c Release -o /out/healthcheck -p:UseAppHost=false

# Variante chiseled "extra" : ICU requis (InvariantGlobalization=false).
FROM mcr.microsoft.com/dotnet/aspnet:10.0.16-noble-chiseled-extra
WORKDIR /app
COPY --from=build /out/app ./
COPY --from=build /out/healthcheck /healthcheck/
USER $APP_UID
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=30s --retries=3 \
  CMD ["dotnet", "/healthcheck/HealthCheck.dll", "http://127.0.0.1:8080/health/live"]
ENTRYPOINT ["dotnet", "Pnmt.Api.dll"]
