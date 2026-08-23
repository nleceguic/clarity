# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY Clarity.sln Directory.Build.props ./
COPY src/ src/

RUN dotnet restore src/Clarity.Api/Clarity.Api.csproj
RUN dotnet publish src/Clarity.Api/Clarity.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "Clarity.Api.dll"]
