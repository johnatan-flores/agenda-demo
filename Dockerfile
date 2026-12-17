# 1) Front-end Angular
FROM node:22-alpine AS web
WORKDIR /src/web
COPY web/package*.json ./
RUN npm ci
COPY web/ ./
RUN npx ng build --configuration production

# 2) API .NET 8 (já com o Angular dentro do wwwroot)
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS api
WORKDIR /src/api
COPY api/*.csproj ./
RUN dotnet restore
COPY api/ ./
COPY --from=web /src/api/wwwroot ./wwwroot
RUN dotnet publish -c Release -o /app --no-restore

# 3) Imagem final, só com o runtime
FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=api /app ./
ENV ASPNETCORE_URLS=http://+:8080 \
    TZ=America/Sao_Paulo
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "Agenda.Api.dll"]
