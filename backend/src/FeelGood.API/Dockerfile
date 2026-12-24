FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/FeelGood.API -c Release -o /app
FROM build AS test
RUN dotnet build tests/FeelGood.Tests -c Release
ENTRYPOINT ["dotnet", "test", "tests/FeelGood.Tests", "-c", "Release", "--no-build"]
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "FeelGood.API.dll"]
