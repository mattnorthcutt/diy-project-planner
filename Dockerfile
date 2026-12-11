# syntax=docker/dockerfile:1
FROM node:24.20.0-bookworm-slim AS frontend
WORKDIR /src/frontend
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0.405 AS build
WORKDIR /src
COPY global.json ./
COPY .config/dotnet-tools.json .config/
COPY backend/DiyPlanner.Api/DiyPlanner.Api.csproj backend/DiyPlanner.Api/
RUN dotnet restore backend/DiyPlanner.Api && dotnet tool restore
COPY backend/DiyPlanner.Api/ backend/DiyPlanner.Api/
COPY --from=frontend /src/frontend/dist/ backend/DiyPlanner.Api/wwwroot/
RUN dotnet publish backend/DiyPlanner.Api -c Release --no-restore -o /publish \
    && ConnectionStrings__DefaultConnection="Host=127.0.0.1;Database=offline_sql_generation" \
       dotnet ef migrations script --project backend/DiyPlanner.Api --configuration Release --no-build --idempotent --output /release/migrations.sql

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16 AS runtime
WORKDIR /app
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080 \
    ProductionDeployment__Enabled=true \
    ProductionDeployment__KeyDirectory=/var/lib/diyplanner/keys
COPY --from=build /publish/ ./
COPY --from=build /release/migrations.sql /release/migrations.sql
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "DiyPlanner.Api.dll"]
