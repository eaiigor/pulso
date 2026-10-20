# Imagem da API para rodar no Docker Compose e no Render.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Pulso.slnx ./
COPY Pulso.Api/Pulso.Api.csproj Pulso.Api/
RUN dotnet restore Pulso.Api/Pulso.Api.csproj
COPY Pulso.Api/ Pulso.Api/
RUN dotnet publish Pulso.Api/Pulso.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Pulso.Api.dll"]
