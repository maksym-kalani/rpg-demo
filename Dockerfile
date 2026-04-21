# Build from repo root:  docker build -f .docker/Dockerfile -t rpgdemo-api .

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore (layer-cache friendly)
COPY RpgDemo.sln ./
COPY src/RpgDemo.Api/RpgDemo.Api.csproj src/RpgDemo.Api/
COPY src/RpgDemo.Business/RpgDemo.Business.csproj src/RpgDemo.Business/
COPY src/RpgDemo.Data/RpgDemo.Data.csproj src/RpgDemo.Data/
COPY tests/RpgDemo.Business.Tests/RpgDemo.Business.Tests.csproj tests/RpgDemo.Business.Tests/
RUN dotnet restore src/RpgDemo.Api/RpgDemo.Api.csproj

# Publish
COPY src/ src/
RUN dotnet publish src/RpgDemo.Api/RpgDemo.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish ./

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "RpgDemo.Api.dll"]