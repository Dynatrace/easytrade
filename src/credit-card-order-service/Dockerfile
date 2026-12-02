FROM eclipse-temurin:21.0.13.1_2-jdk-resolute@sha256:bafa85c7fec16609937ed516e7d9218ff5b9a1f09eb8d61fb58be9ecbcf37b67 AS build

WORKDIR /src
COPY ["proto/common.proto", "proto/credit_card_order_service.proto", "credit-card-order-service/src/main/proto/"]
COPY ["credit-card-order-service/build.gradle", "credit-card-order-service/settings.gradle", "credit-card-order-service/gradlew", "credit-card-order-service/"]
COPY ["credit-card-order-service/gradle", "credit-card-order-service/gradle"]

WORKDIR /src/credit-card-order-service
RUN ./gradlew dependencies

COPY ["credit-card-order-service/src", "./src"]

RUN ./gradlew test bootJar

FROM eclipse-temurin:21.0.13.1_2-jre-alpine-3.24@sha256:5d7689f47d670aca766b9503a70bccc2d73b4eb9221ae8f714ae958313c4ce70

ARG GIT_COMMIT=unspecified
ENV DT_LIVEDEBUGGER_COMMIT=$GIT_COMMIT

ARG GIT_ORIGIN=unspecified
ENV DT_LIVEDEBUGGER_REMOTE_ORIGIN=$GIT_ORIGIN

RUN apk upgrade --no-cache \
    && addgroup --system --gid 3369 easytrade \
    && adduser --system --ingroup easytrade --uid 3369 easytrade
USER easytrade:easytrade
WORKDIR /home/easytrade

COPY --from=build --chown=easytrade:easytrade ["/src/credit-card-order-service/build/libs/*.jar", "app.jar"]

CMD ["java", "-jar", "app.jar"]
