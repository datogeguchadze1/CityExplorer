# The Lantern API as a container (Render builds this; the website is served separately by Vercel).
#   docker build -t lantern-api .
#   docker run --rm -p 10000:10000 -e ConnectionStrings__Default=... -e Jwt__Key=... lantern-api

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Restore first, so the package layer is cached while only code changes.
COPY dotnet-tools.json ./
COPY backend/Lantern.Api/Lantern.Api.csproj backend/Lantern.Api/
RUN dotnet restore backend/Lantern.Api/Lantern.Api.csproj -r linux-x64
COPY backend/Lantern.Api/ backend/Lantern.Api/
RUN dotnet publish backend/Lantern.Api/Lantern.Api.csproj -c Release -r linux-x64 --self-contained false --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=10000 \
    DOTNET_gcServer=0
EXPOSE 10000
# The image's built-in unprivileged user.
USER $APP_UID
ENTRYPOINT ["dotnet", "Lantern.Api.dll"]
