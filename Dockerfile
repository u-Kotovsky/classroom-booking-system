FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY src/ClassroomBooking.Api/ClassroomBooking.Api.csproj src/ClassroomBooking.Api/
COPY src/ClassroomBooking.Bookings/ClassroomBooking.Bookings.csproj src/ClassroomBooking.Bookings/
COPY src/ClassroomBooking.Classrooms/ClassroomBooking.Classrooms.csproj src/ClassroomBooking.Classrooms/
COPY src/ClassroomBooking.Schedule/ClassroomBooking.Schedule.csproj src/ClassroomBooking.Schedule/
COPY src/ClassroomBooking.Users/ClassroomBooking.Users.csproj src/ClassroomBooking.Users/
COPY src/ClassroomBooking.Contracts/ClassroomBooking.Contracts.csproj src/ClassroomBooking.Contracts/
RUN dotnet restore src/ClassroomBooking.Api/ClassroomBooking.Api.csproj
COPY src/ src/
RUN dotnet publish src/ClassroomBooking.Api/ClassroomBooking.Api.csproj \
    -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl sqlite3 \
    && rm -rf /var/lib/apt/lists/*
COPY --from=build /app/publish ./
# Каталоги томов принадлежат непривилегированному пользователю (app, UID 1654).
# Docker копирует владельца из образа при первой инициализации именованного тома.
RUN mkdir -p /app/data /app/keys && chown -R app:app /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER app
HEALTHCHECK --interval=30s --timeout=5s --start-period=40s --retries=3 \
    CMD curl -fsS http://127.0.0.1:8080/healthz || exit 1
ENTRYPOINT ["dotnet", "ClassroomBooking.Api.dll"]