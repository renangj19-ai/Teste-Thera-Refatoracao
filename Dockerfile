FROM node:22-alpine AS dados
WORKDIR /fonte
COPY scripts/gerar-dados.js scripts/
RUN node scripts/gerar-dados.js 20261130

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /fonte
COPY Directory.Build.props global.json NuGet.Config ./
COPY src/Refatoracao.Domain/*.csproj src/Refatoracao.Domain/
COPY src/Refatoracao.Application/*.csproj src/Refatoracao.Application/
COPY src/Refatoracao.Infrastructure/*.csproj src/Refatoracao.Infrastructure/
COPY src/Refatoracao.Api/*.csproj src/Refatoracao.Api/
COPY tools/Refatoracao.Carga/*.csproj tools/Refatoracao.Carga/
RUN dotnet restore src/Refatoracao.Api && dotnet restore tools/Refatoracao.Carga
COPY src/ src/
COPY tools/Refatoracao.Carga/ tools/Refatoracao.Carga/
COPY sql/*.sql sql/

FROM build AS publicar-api
RUN dotnet publish src/Refatoracao.Api -c Release --no-restore -o /publicado

FROM build AS publicar-carga
RUN dotnet publish tools/Refatoracao.Carga -c Release --no-restore -o /publicado

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS carga
WORKDIR /app
COPY --from=publicar-carga /publicado/ ./
COPY --from=dados /fonte/sql/dados/ sql/dados/
USER $APP_UID
ENTRYPOINT ["dotnet", "Refatoracao.Carga.dll"]
CMD ["--inicializar"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS api
WORKDIR /app
COPY --from=publicar-api /publicado/ ./
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Refatoracao.Api.dll"]
