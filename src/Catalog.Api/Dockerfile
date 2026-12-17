# Stage 1: build the app with the full SDK.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo

# Copied first, so packages are downloaded again only when these files change.
COPY Directory.Build.props ./
COPY src/Store.Messaging/Store.Messaging.csproj src/Store.Messaging/
COPY src/Store.Web/Store.Web.csproj src/Store.Web/
COPY src/Catalog.Api/Catalog.Api.csproj src/Catalog.Api/
RUN dotnet restore src/Catalog.Api/Catalog.Api.csproj

COPY src/Store.Messaging/ src/Store.Messaging/
COPY src/Store.Web/ src/Store.Web/
COPY src/Catalog.Api/ src/Catalog.Api/
RUN dotnet publish src/Catalog.Api/Catalog.Api.csproj -c Release --no-restore -o /app

# Stage 2: the final image has only the runtime and our app.
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app ./
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Catalog.Api.dll"]
