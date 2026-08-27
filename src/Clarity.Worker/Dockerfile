# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY Clarity.sln Directory.Build.props ./
COPY src/ src/

RUN dotnet restore src/Clarity.Worker/Clarity.Worker.csproj
RUN dotnet publish src/Clarity.Worker/Clarity.Worker.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

# Phase 19: Worker now hosts a minimal Kestrel listener for /health and /metrics (see Program.cs) —
# not published to the host by default, see infrastructure/docker-compose.yml's comment.
ENV ASPNETCORE_URLS=http://+:8081
EXPOSE 8081

ENTRYPOINT ["dotnet", "Clarity.Worker.dll"]
