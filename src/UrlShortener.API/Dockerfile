# Built from the repository root: docker build -f src/UrlShortener.API/Dockerfile .

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["src/UrlShortener.API/UrlShortener.API.csproj", "src/UrlShortener.API/"]
RUN dotnet restore "src/UrlShortener.API/UrlShortener.API.csproj"
COPY . .
WORKDIR "/src/src/UrlShortener.API"
RUN dotnet build "UrlShortener.API.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "UrlShortener.API.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "UrlShortener.API.dll"]
