# syntax=docker/dockerfile:1

#FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY src/ClassroomBooking.Contracts/ClassroomBooking.Contracts.csproj   src/ClassroomBooking.Contracts/
COPY src/ClassroomBooking.Api/ClassroomBooking.Api.csproj               src/ClassroomBooking.Api/
COPY src/ClassroomBooking.Bookings/ClassroomBooking.Bookings.csproj     src/ClassroomBooking.Bookings/
COPY src/ClassroomBooking.Classrooms/ClassroomBooking.Classrooms.csproj src/ClassroomBooking.Classrooms/
COPY src/ClassroomBooking.Schedule/ClassroomBooking.Schedule.csproj     src/ClassroomBooking.Schedule/
COPY src/ClassroomBooking.Users/ClassroomBooking.Users.csproj           src/ClassroomBooking.Users/
RUN dotnet restore src/ClassroomBooking.Api/ClassroomBooking.Api.csproj

COPY . .
RUN dotnet publish src/ClassroomBooking.Api/ClassroomBooking.Api.csproj \
    -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app

# curl — для HEALTHCHECK. Клиент SQLite/PostgreSQL в образе приложения не нужен:
# резервное копирование выполняется в контейнере БД (pg_dump/pg_restore).
RUN apt-get update \
 && apt-get install -y --no-install-recommends curl \
 && rm -rf /var/lib/apt/lists/* \
 && mkdir -p /app/keys \
 && chown -R app:app /app

COPY --from=build --chown=app:app /app/publish .

# Пользователь app (UID 1654) встроен в образы .NET 8+.
USER app

ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080 \
    DataProtection__KeysPath=/app/keys \
    DOTNET_EnableDiagnostics=0

EXPOSE 8080
VOLUME ["/app/keys"]

HEALTHCHECK --interval=15s --timeout=5s --start-period=40s --retries=5 \
    CMD curl -fsS http://127.0.0.1:8080/healthz || exit 1

ENTRYPOINT ["dotnet", "ClassroomBooking.Api.dll"]