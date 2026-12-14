# Build
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY . .

RUN dotnet restore src/Pos.Api/Pos.Api.csproj
RUN dotnet publish src/Pos.Api/Pos.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

# Runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1

EXPOSE 8080

COPY --from=build /app/publish .

# Vercel routes to port 80 by default. Keep root so Kestrel can bind it;
# setting PORT=8080 in Vercel also works.
ENTRYPOINT ["dotnet", "Pos.Api.dll"]
