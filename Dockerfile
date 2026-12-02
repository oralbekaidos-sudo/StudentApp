# StudentApp — көп кезеңді (multi-stage) Docker образы
# Құрастыру:  docker build -t studentapp .
# Толық орта (қосымша + PostgreSQL):  docker compose up -d   (README → Docker)

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY StudentApp/StudentApp.csproj StudentApp/
RUN dotnet restore StudentApp/StudentApp.csproj
COPY StudentApp/ StudentApp/
RUN dotnet publish StudentApp/StudentApp.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
# PDF ведомость үшін қазақ әріптері бар қаріп (DejaVu Sans) және QuestPDF-ке қажет fontconfig
RUN apt-get update \
    && apt-get install -y --no-install-recommends fonts-dejavu-core libfontconfig1 \
    && rm -rf /var/lib/apt/lists/*
# Жазуға рұқсат керек бумалар: жүктелген аватарлар және Data Protection кілттері (томдар осында қосылады)
RUN mkdir -p /app/wwwroot/uploads/avatars /keys /app/App_Data && chown -R app:app /app/wwwroot/uploads /keys /app/App_Data
USER app
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DataProtection__KeysPath=/keys
EXPOSE 8080
ENTRYPOINT ["dotnet", "StudentApp.dll"]
