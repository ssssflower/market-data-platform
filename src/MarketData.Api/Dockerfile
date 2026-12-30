# ---- build ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY MarketData.slnx ./
COPY src/MarketData.Core/MarketData.Core.csproj src/MarketData.Core/
COPY src/MarketData.Api/MarketData.Api.csproj src/MarketData.Api/
RUN dotnet restore src/MarketData.Api/MarketData.Api.csproj
COPY . .
RUN dotnet publish src/MarketData.Api/MarketData.Api.csproj -c Release -o /app /p:UseAppHost=false

# ---- runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_URLS=http://+:8080
ENV MarketData__Mode=mock
EXPOSE 8080
ENTRYPOINT ["dotnet", "MarketData.Api.dll"]
