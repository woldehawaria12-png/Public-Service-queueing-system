# Build stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY BusQueue.Api/BusQueue.Api.csproj BusQueue.Api/
RUN dotnet restore BusQueue.Api/BusQueue.Api.csproj

COPY BusQueue.Api/ BusQueue.Api/
RUN dotnet publish BusQueue.Api/BusQueue.Api.csproj -c Release -o /app/publish --no-restore

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
ENV DOTNET_RUNNING_IN_CONTAINER=true

EXPOSE 8080
ENTRYPOINT ["dotnet", "BusQueue.Api.dll"]
