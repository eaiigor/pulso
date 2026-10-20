@echo off
rem Sobe o Pulso inteiro na maquina: banco (Docker), API e front, e abre o navegador.
rem Para parar: feche as janelas "Pulso API" e "Pulso Web". O banco continua no Docker.
title Pulso
cd /d "%~dp0"

docker info >nul 2>&1 && goto banco
echo Abrindo o Docker Desktop, aguarde...
start "" "%ProgramFiles%\Docker\Docker\Docker Desktop.exe"
:esperar_docker
timeout /t 3 /nobreak >nul
docker info >nul 2>&1 || goto esperar_docker

:banco
echo Subindo o banco...
docker compose up -d --wait || goto erro

echo Subindo a API...
start "Pulso API" /d "%~dp0api" cmd /k dotnet run --project Pulso.Api

if not exist "web\node_modules" (
  echo Instalando os pacotes do front, so na primeira vez...
  pushd web
  call npm install || goto erro
  popd
)

echo Subindo o front...
start "Pulso Web" /d "%~dp0web" cmd /k npm start

echo Esperando o front ficar pronto...
:esperar_front
timeout /t 2 /nobreak >nul
curl -s -o nul http://localhost:4200 || goto esperar_front

start "" http://localhost:4200
exit /b

:erro
echo.
echo Algo deu errado. Veja a mensagem acima.
pause
