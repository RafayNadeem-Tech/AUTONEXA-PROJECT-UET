# AutoNexa backend only (C#/.NET + external MySQL 8.0). Android app
# is built on Rafay's Windows laptop. MySQL runs separately/private.
# Build: docker build -t autonexa-backend .
# Run with persistent /data volume and secrets from server environment.
# Put HTTPS in front with hosting/reverse proxy. Never bake secrets in.
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY src/AutoNexaBackend/ ./AutoNexaBackend/
RUN dotnet publish AutoNexaBackend/AutoNexaBackend.csproj -c Release -o /app -p:PublishReadyToRun=true

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app ./
RUN mkdir -p /data/uploads && chown -R app:app /app /data
USER app
# Production fail-closed: host MUST also set AUTONEXA_MYSQL_CONNECTION
# (private MySQL, SslMode=Required), AUTONEXA_HASH_PEPPER, AllowedHosts,
# SMTP secrets (and trusted-proxy list if used), or the backend refuses
# to start. Keep /data uploads volume private, never web-served.
ENV AUTONEXA_ENVIRONMENT=Production \
    AUTONEXA_URLS=http://0.0.0.0:5080 \
    AUTONEXA_UPLOAD_DIR=/data/uploads
EXPOSE 5080
ENTRYPOINT ["dotnet", "AutoNexaBackend.dll"]
