FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /app
COPY StatsHubLoader.sln .
COPY src/StatsHubLoader.Worker/StatsHubLoader.Worker.csproj src/StatsHubLoader.Worker/
COPY src/StatsHubLoader.Application/StatsHubLoader.Application.csproj src/StatsHubLoader.Application/
COPY src/StatsHubLoader.Domain/StatsHubLoader.Domain.csproj src/StatsHubLoader.Domain/
COPY src/StatsHubLoader.Infrastructure/StatsHubLoader.Infrastructure.csproj src/StatsHubLoader.Infrastructure/
COPY tests/StatsHubLoader.Tests/StatsHubLoader.Tests.csproj tests/StatsHubLoader.Tests/
RUN dotnet restore
COPY . .

RUN dotnet publish src/StatsHubLoader.Worker/StatsHubLoader.Worker.csproj -c Release -o out
FROM mcr.microsoft.com/dotnet/runtime:9.0
WORKDIR /app
COPY --from=build /app/out .
ENTRYPOINT ["dotnet", "StatsHubLoader.Worker.dll"]