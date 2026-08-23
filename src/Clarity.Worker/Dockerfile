# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY Clarity.sln Directory.Build.props ./
COPY src/ src/

RUN dotnet restore src/Clarity.Worker/Clarity.Worker.csproj
RUN dotnet publish src/Clarity.Worker/Clarity.Worker.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/runtime:9.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "Clarity.Worker.dll"]
