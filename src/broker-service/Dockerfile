# https://mcr.microsoft.com/v2/dotnet/sdk/tags/list
FROM mcr.microsoft.com/dotnet/sdk:10.0.405-noble@sha256:8e275ae10c1e25bad09a33afd15ae38a96fb8c7b7183b3a158a35d58e4dd46da AS build

WORKDIR /src
COPY ["proto/", "proto/"]
COPY ["broker-service/", "broker-service/"]

WORKDIR /src/broker-service
RUN dotnet test test/BrokerService.test.csproj \
    && dotnet publish src/BrokerService.csproj -o /publish

# https://mcr.microsoft.com/v2/dotnet/aspnet/tags/list
FROM mcr.microsoft.com/dotnet/aspnet:10.0.16-alpine3.24@sha256:9dd98219c969bce690111b002347724bbcb903c4604ec3bd09b452ed640b816a AS runtime

# fix a problem with inotify instance limit
# https://stackoverflow.com/a/67111195
ENV DOTNET_HOSTBUILDER__RELOADCONFIGONCHANGE=false

RUN apk add --no-cache icu-libs \
    && apk upgrade --no-cache \
    && addgroup -S -g 10001 easytrade \
    && adduser -S -D -H -h /nonexistent -s /sbin/nologin -u 10001 -G easytrade easytrade
WORKDIR /app
USER 10001:10001

COPY --from=build ["/publish", "./"]

ENV ASPNETCORE_ENVIRONMENT=Development
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false

ENTRYPOINT ["dotnet", "BrokerService.dll"]
