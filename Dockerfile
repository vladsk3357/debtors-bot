FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY DebtorsBot.slnx ./
COPY src/DebtorsBot.Domain/DebtorsBot.Domain.csproj src/DebtorsBot.Domain/
COPY src/DebtorsBot.Application/DebtorsBot.Application.csproj src/DebtorsBot.Application/
COPY src/DebtorsBot.Infrastructure/DebtorsBot.Infrastructure.csproj src/DebtorsBot.Infrastructure/
COPY src/DebtorsBot.Host/DebtorsBot.Host.csproj src/DebtorsBot.Host/

RUN dotnet restore src/DebtorsBot.Host/DebtorsBot.Host.csproj

COPY src/ src/

RUN dotnet publish src/DebtorsBot.Host/DebtorsBot.Host.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "DebtorsBot.Host.dll"]
