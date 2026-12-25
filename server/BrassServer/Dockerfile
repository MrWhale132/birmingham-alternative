# Build from the repository root so digital/Assets/Scripts/Core is in context:
#   docker build -f server/BrassServer/Dockerfile -t brass-server .
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Copy only the shared pure C# engine and the server project
COPY digital/Assets/Scripts/Core/ digital/Assets/Scripts/Core/
COPY server/BrassServer/BrassServer.csproj server/BrassServer/
RUN dotnet restore server/BrassServer/BrassServer.csproj

COPY server/BrassServer/ server/BrassServer/
RUN dotnet publish server/BrassServer/BrassServer.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://0.0.0.0:8080
ENV DOTNET_EnableDiagnostics=0

EXPOSE 8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "BrassServer.dll"]
