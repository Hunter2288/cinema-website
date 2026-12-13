FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY PokazTiney.Api/PokazTiney.Api.csproj PokazTiney.Api/
RUN dotnet restore PokazTiney.Api/PokazTiney.Api.csproj

COPY PokazTiney.Api/ PokazTiney.Api/
WORKDIR /src/PokazTiney.Api
RUN dotnet build PokazTiney.Api.csproj --configuration Release --no-restore
RUN dotnet publish PokazTiney.Api.csproj --configuration Release --no-build --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_ENVIRONMENT=Staging
ENV ALLOWED_ORIGINS=https://pokaz-tinei-frontend.onrender.com
ENV PORT=10000
RUN mkdir -p /app/data
VOLUME ["/app/data"]
COPY --from=build /app/publish .
EXPOSE 10000
ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://+:${PORT:-10000} dotnet PokazTiney.Api.dll"]
