# Build stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY BusQueue.Client.csproj ./
COPY BusQueue.Server/BusQueue.Server.csproj BusQueue.Server/
RUN dotnet restore BusQueue.Server/BusQueue.Server.csproj

COPY . .
RUN dotnet publish BusQueue.Server/BusQueue.Server.csproj -c Release -o /app/publish --no-restore

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
ENV DOTNET_RUNNING_IN_CONTAINER=true

EXPOSE 8080
ENTRYPOINT ["dotnet", "BusQueue.Server.dll"]
