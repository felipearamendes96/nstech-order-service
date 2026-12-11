# Sem recurso exclusivo do BuildKit (como RUN --mount), para construir também no construtor clássico.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /app

# Só os arquivos de projeto primeiro: a restauração fica em cache enquanto as dependências não mudam.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/OrderService.Domain/OrderService.Domain.csproj src/OrderService.Domain/
COPY src/OrderService.Application/OrderService.Application.csproj src/OrderService.Application/
COPY src/OrderService.Infrastructure/OrderService.Infrastructure.csproj src/OrderService.Infrastructure/
COPY src/OrderService.Api/OrderService.Api.csproj src/OrderService.Api/
RUN dotnet restore src/OrderService.Api/OrderService.Api.csproj

COPY src/ src/
RUN dotnet publish src/OrderService.Api/OrderService.Api.csproj --no-restore --configuration Release --output /publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /publish .

# Usuário sem privilégio que já vem na imagem.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "OrderService.Api.dll"]
