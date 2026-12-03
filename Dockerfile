# syntax=docker/dockerfile:1

# ---- build: compila a API e gera o migration bundle ----
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Restore numa camada própria: só reexecuta quando o .csproj muda.
COPY dotnet-tools.json ./
COPY src/OrdersApi.Api/OrdersApi.Api.csproj src/OrdersApi.Api/
RUN dotnet restore src/OrdersApi.Api/OrdersApi.Api.csproj && dotnet tool restore

COPY src/ src/
RUN dotnet publish src/OrdersApi.Api -c Release -o /out/app --no-restore
# O factory exige a connection string; no build ela não é usada (o bundle recebe a real ao rodar).
RUN ConnectionStrings__Orders="Host=unused" dotnet ef migrations bundle -p src/OrdersApi.Api --configuration Release -o /out/efbundle

# ---- migrate: roda as migrations e sai (job separado do deploy) ----
FROM mcr.microsoft.com/dotnet/aspnet:11.0-resolute-chiseled AS migrate
WORKDIR /app
COPY --from=build /out/efbundle ./efbundle
ENTRYPOINT ["./efbundle"]

# ---- api: imagem final, sem shell, usuário não-root ----
FROM mcr.microsoft.com/dotnet/aspnet:11.0-resolute-chiseled AS api
WORKDIR /app
COPY --from=build /out/app ./
EXPOSE 8080
ENTRYPOINT ["dotnet", "OrdersApi.Api.dll"]
