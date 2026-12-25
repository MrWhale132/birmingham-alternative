# Build from the repository root so digital/Assets/Scripts/Core is in context:
#   docker build -f server/BrassServer/Dockerfile -t brass-server .
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY digital/Assets/Scripts/Core/ digital/Assets/Scripts/Core/
COPY server/BrassServer/ server/BrassServer/

RUN dotnet publish server/BrassServer/BrassServer.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "BrassServer.dll"]
