# ==========================================
# ЭТАП 1: Сборка (Build)
# ==========================================
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Копирование файлов проектов для кэширования восстановления зависимостей
COPY ["src/ClassroomBooking.Api/ClassroomBooking.Api.csproj", "src/ClassroomBooking.Api/"]
COPY ["src/ClassroomBooking.Bookings/ClassroomBooking.Bookings.csproj", "src/ClassroomBooking.Bookings/"]
COPY ["src/ClassroomBooking.Classrooms/ClassroomBooking.Classrooms.csproj", "src/ClassroomBooking.Classrooms/"]
COPY ["src/ClassroomBooking.Contracts/ClassroomBooking.Contracts.csproj", "src/ClassroomBooking.Contracts/"]
COPY ["src/ClassroomBooking.Schedule/ClassroomBooking.Schedule.csproj", "src/ClassroomBooking.Schedule/"]
COPY ["src/ClassroomBooking.Users/ClassroomBooking.Users.csproj", "src/ClassroomBooking.Users/"]

RUN dotnet restore "src/ClassroomBooking.Api/ClassroomBooking.Api.csproj"

# Копирование исходного кода и сборка
COPY . .
WORKDIR "/src/src/ClassroomBooking.Api"
RUN dotnet build -c Release -o /app/build

# ==========================================
# ЭТАП 2: Публикация (Publish)
# ==========================================
FROM build AS publish
RUN dotnet publish -c Release -o /app/publish /p:UseAppHost=false

# ==========================================
# ЭТАП 3: Выполнение (Runtime)
# ==========================================
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app

# Создание директорий для постоянного хранения
RUN mkdir -p /app/data /app/keys && \
    chown -R 1654:1654 /app/data /app/keys

COPY --from=publish /app/publish .

# Базовые переменные окружения
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
ENV ConnectionStrings__ClassroomBooking="Data Source=/app/data/app.db;Default Timeout=30"
ENV DataProtection__KeysPath="/app/keys"

EXPOSE 8080

ENTRYPOINT ["dotnet", "ClassroomBooking.Api.dll"]