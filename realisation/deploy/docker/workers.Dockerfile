# Contexte : racine du depot (docker build -f realisation/deploy/docker/workers.Dockerfile .).
FROM mcr.microsoft.com/dotnet/sdk:10.0.405-noble AS build
WORKDIR /src
COPY realisation/src/backend/ backend/
COPY realisation/deploy/docker/healthcheck/ healthcheck/
RUN dotnet publish backend/src/Pnmt.Workers/Pnmt.Workers.csproj -c Release -o /out/app -p:UseAppHost=false
RUN dotnet publish healthcheck/HealthCheck.csproj -c Release -o /out/healthcheck -p:UseAppHost=false

# Non chiseled : accueillera les outils OCR/PDF a l'iteration 02 (D5).
# WORKER_PROFILE est obligatoire : aucune valeur par defaut, le processus s'arrete sans lui.
FROM mcr.microsoft.com/dotnet/aspnet:10.0.16-noble
WORKDIR /app
COPY --from=build /out/app ./
COPY --from=build /out/healthcheck /healthcheck/
USER $APP_UID
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=30s --retries=3 \
  CMD ["dotnet", "/healthcheck/HealthCheck.dll", "http://127.0.0.1:8080/health/live"]
ENTRYPOINT ["dotnet", "Pnmt.Workers.dll"]
