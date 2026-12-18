FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["PortfolioAPI/PortfolioAPI.csproj", "PortfolioAPI/"]
RUN dotnet restore "PortfolioAPI/PortfolioAPI.csproj"

COPY . .
WORKDIR "/src/PortfolioAPI"
RUN dotnet publish "PortfolioAPI.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080
ENTRYPOINT ["dotnet", "PortfolioAPI.dll"]
