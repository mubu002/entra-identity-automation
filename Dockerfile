FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY IdentityAutomation.sln Directory.Build.props global.json ./
COPY src/IdentityAutomation.Domain/IdentityAutomation.Domain.csproj src/IdentityAutomation.Domain/
COPY src/IdentityAutomation.Application/IdentityAutomation.Application.csproj src/IdentityAutomation.Application/
COPY src/IdentityAutomation.Infrastructure/IdentityAutomation.Infrastructure.csproj src/IdentityAutomation.Infrastructure/
COPY src/IdentityAutomation.Web/IdentityAutomation.Web.csproj src/IdentityAutomation.Web/
COPY tests/IdentityAutomation.Tests/IdentityAutomation.Tests.csproj tests/IdentityAutomation.Tests/

RUN dotnet restore IdentityAutomation.sln

COPY . .
RUN dotnet publish src/IdentityAutomation.Web/IdentityAutomation.Web.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
RUN mkdir -p /app/App_Data && chown -R app:app /app
COPY --from=build /app/publish .
USER app

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
ENV Auth__Mode=Demo
ENV Directory__Mode=Mock
ENV ConnectionStrings__Audit="Data Source=/app/App_Data/identity-automation.db"

EXPOSE 8080
ENTRYPOINT ["dotnet", "IdentityAutomation.Web.dll"]
