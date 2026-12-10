# ---------- Build ----------
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY BLIS.sln ./
COPY src/BLIS.Web/BLIS.Web.csproj src/BLIS.Web/
RUN dotnet restore src/BLIS.Web/BLIS.Web.csproj
COPY src/ src/
RUN dotnet publish src/BLIS.Web/BLIS.Web.csproj -c Release -o /app --no-restore /p:UseAppHost=false

# ---------- Run ----------
FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
# TZ: schedules (daily backup, Telegram reminders) run on Cambodia time (tzdata is in the base image).
ENV TZ=Asia/Phnom_Penh \
    ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    ConnectionStrings__Sqlite="Data Source=/data/blis.db" \
    Backup__Directory=/data/backups \
    Storage__UploadsDirectory=/data/uploads \
    DataProtection__KeysDirectory=/data/keys
COPY --from=build /app ./
RUN mkdir -p /data && chown -R app:app /data
USER app
VOLUME /data
EXPOSE 8080
ENTRYPOINT ["dotnet", "BLIS.Web.dll"]
